using Microsoft.Extensions.Logging;
using SFA.DAS.Learning.Command.UpdateLearner;
using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Domain.Events;
using SFA.DAS.Learning.Domain.Extensions;
using SFA.DAS.Learning.Domain.Factories;
using SFA.DAS.Learning.Domain.Repositories;
using SFA.DAS.Learning.Enums;
using SFA.DAS.Learning.Infrastructure.Configuration;

namespace SFA.DAS.Learning.Command.CreateDraftApprenticeshipLearning;

public class CreateDraftApprenticeshipLearningCommandHandler : ICommandHandler<CreateDraftApprenticeshipLearningCommand, CreateDraftApprenticeshipLearningCommandResult?>
{
    private readonly ILearnerFactory _learnerFactory;
    private readonly ILearnerRepository _learnerRepository;
    private readonly IApprenticeshipLearningRepository _apprenticeshipLearningRepository;
    private readonly ApprenticeshipOptInConfiguration _optInConfiguration;
    private readonly ILogger<CreateDraftApprenticeshipLearningCommandHandler> _logger;

    public CreateDraftApprenticeshipLearningCommandHandler(
        ILearnerFactory learnerFactory,
        ILearnerRepository learnerRepository,
        IApprenticeshipLearningRepository apprenticeshipLearningRepository,
        ApprenticeshipOptInConfiguration optInConfiguration,
        ILogger<CreateDraftApprenticeshipLearningCommandHandler> logger)
    {
        _learnerFactory = learnerFactory;
        _learnerRepository = learnerRepository;
        _apprenticeshipLearningRepository = apprenticeshipLearningRepository;
        _optInConfiguration = optInConfiguration;
        _logger = logger;
    }

    public async Task<CreateDraftApprenticeshipLearningCommandResult?> Handle(CreateDraftApprenticeshipLearningCommand command, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Handling CreateDraftApprenticeshipLearningCommand");

        var learner = await GetOrCreateLearner(command);

        var removedLearningKey = await RemoveMissingCourseIfUnambiguous(command, learner);

        var learnings = await _apprenticeshipLearningRepository.GetAllByLearnerKey(learner.Key, ukprn: command.Ukprn, courseCode: command.TrainingCode);

        var historicLearnings = await _apprenticeshipLearningRepository.GetAllByLearnerKey(learner.Key);
        var isNewApprenticeshipLearner = historicLearnings.All(l => l.Episodes.All(e => e.IsRemoved || !e.IsApproved));
        

        var existingLearning = SelectExistingLearningToUpdate(learnings);

        // no unapproved draft and no single unambiguous reinstatement candidate - create a new one
        if (existingLearning == null)
        {
            var createResult = await CreateDraftLearning(command, learner, isNewApprenticeshipLearner);
            createResult.RemovedLearningKey = removedLearningKey;

            if (isNewApprenticeshipLearner) createResult.ChangeDetails.Add(LearningUpdateChanges.NewApprenticeshipLearner);

            _logger.LogInformation("Successfully created draft learning with key {LearningKey}", createResult.LearningKey);
            return createResult;
        }

        // otherwise update the existing unapproved (or reinstated) apprenticeship with new details
        var updateModel = command.LearningUpdateContext;

        var learningChanges = existingLearning.Update(updateModel);
        UpdateFundingPlatformIfUnapproved(existingLearning.LatestEpisode, isNewApprenticeshipLearner);
        var learnerChanges = learner.Update(updateModel);
        var changes = learningChanges.Concat(learnerChanges).ToList();
        if (isNewApprenticeshipLearner) changes.Add(LearningUpdateChanges.NewApprenticeshipLearner);

        _logger.LogInformation("Updating repository for learner with key {LearningKey} with changes: {Changes}", existingLearning.Key, changes);

        if (changes.Any(x => x != LearningUpdateChanges.NewApprenticeshipLearner))
            existingLearning.AddEvent(ApprenticeshipLearningChangedEvent.From(existingLearning, command.AcademicYear, ApprenticeshipLearningOperation.Updated, changes));

        if (changes.Any(x => x == LearningUpdateChanges.PersonalDetails))
        {
            var episode = existingLearning.Episodes.Single(x => x.Ukprn == command.Ukprn);
            learner.AddEvent(PersonalDetailsChangedEvent.From(learner, existingLearning, episode));
        }

        await _learnerRepository.Update(learner);
        await _apprenticeshipLearningRepository.Update(existingLearning);

        _logger.LogInformation("Successfully updated learning with key {LearningKey}", existingLearning.Key);

        // a reinstatement can carry changes that need further approval, so the change details and flag go back to the caller
        var changeDetails = existingLearning.ChangeDetails
            .Select(x => (UpdateLearnerResult.Change)x)
            .Concat(learnerChanges.Select(x => (UpdateLearnerResult.Change)x))
            .ToList();
        if (isNewApprenticeshipLearner) changeDetails.Add(LearningUpdateChanges.NewApprenticeshipLearner);

        var result = BuildResult(existingLearning, learner, changeDetails);
        result.RemovedLearningKey = removedLearningKey;
        return result;
    }

    private static CreateDraftApprenticeshipLearningCommandResult BuildResult(
        ApprenticeshipLearningDomainModel learning,
        LearnerDomainModel learner,
        List<UpdateLearnerResult.Change> changeDetails)
    {
        return new CreateDraftApprenticeshipLearningCommandResult
        {
            ChangeDetails = changeDetails,
            LearnerKey = learner.Key,
            AgeAtStartOfLearning = learning.AgeAtStartOfLearning(learner.ToModel()),
            LearningKey = learning.Key,
            LearningEpisodeKey = learning.LatestEpisode.Key,
            ApprovalsApprenticeshipId = learning.LatestEpisode.ApprovalsApprenticeshipId,
            IsApproved = learning.LatestEpisode.IsApproved,
            FurtherApprovalNeeded = learning.LatestEpisode.FurtherApprovalNeeded,
            IsPaidByDas = learning.LatestEpisode.IsPaidByDas,
            LearningType = learning.LearningType,
            Prices = learning.LatestEpisode.EpisodePrices
                .Select(x => (UpdateLearnerResult.EpisodePrice)x)
                .ToList()
        };
    }

    private static ApprenticeshipLearningDomainModel? SelectExistingLearningToUpdate(List<ApprenticeshipLearningDomainModel> learnings)
    {
        // an unapproved draft can't legitimately pile up - if it ever does, that's an invariant break worth surfacing, not silently resolving
        var unapprovedCandidate = learnings.SingleOrDefault(l => !l.LatestEpisode.IsApproved);
        if (unapprovedCandidate != null)
        {
            return unapprovedCandidate;
        }

        // reinstatement candidates are always approved-and-removed - drafts are never returned by GET, so SLD can never DELETE one
        var reinstatementCandidates = learnings.Where(l => l.LatestEpisode.IsApproved && l.LatestEpisode.IsRemoved).ToList();

        // exactly one unambiguous candidate: reinstate it. Zero, or more than one (can't tell which is the "right" one to resume): create a fresh row instead of guessing
        return reinstatementCandidates.Count == 1 ? reinstatementCandidates.Single() : null;
    }

    // Draft Removal-by-omission due to course change: if the learner has exactly one other unapproved (not-removed)
    // course draft for this UKPRN then mark it as removed. This only applies to the given AY - drafts in other AYs are not
    // removal candidates.
    // Nb. if there are multiple other unapproved courses overlapping this AY, we can't tell which (if any) is the one to remove, so we leave them all alone.
    // Nb. also, this will change when we can deal with >1 item in the payload, but for now we only ever POST one course at a time.
    private async Task<Guid?> RemoveMissingCourseIfUnambiguous(CreateDraftApprenticeshipLearningCommand command, LearnerDomainModel learner)
    {
        var otherUnapprovedLearnings = (await _apprenticeshipLearningRepository.GetOtherUnapprovedCourseLearnings(learner.Key, command.Ukprn, command.TrainingCode))
            .Where(l => l.OverlapsAcademicYear(command.AcademicYear))
            .ToList();

        if (otherUnapprovedLearnings.Count != 1)
        {
            if (otherUnapprovedLearnings.Count > 1)
            {
                _logger.LogInformation(
                    "Not removing any unapproved apprenticeship course for learner {LearnerKey} - {Count} other unapproved courses found, ambiguous which (if any) is missing",
                    learner.Key, otherUnapprovedLearnings.Count);
            }

            return null;
        }

        var missingLearning = otherUnapprovedLearnings.Single();

        _logger.LogInformation(
            "Marking missing apprenticeship course as removed for learner {LearnerKey}: learning {LearningKey}, TrainingCode {TrainingCode} - learner switched to TrainingCode {NewTrainingCode}",
            learner.Key, missingLearning.Key, missingLearning.TrainingCode, command.TrainingCode);

        missingLearning.RemoveLearner();
        missingLearning.AddEvent(ApprenticeshipLearningChangedEvent.From(missingLearning, command.AcademicYear, ApprenticeshipLearningOperation.Removed));

        await _apprenticeshipLearningRepository.Update(missingLearning);

        return missingLearning.Key;
    }

    private async Task<LearnerDomainModel> GetOrCreateLearner(CreateDraftApprenticeshipLearningCommand command)
    {
        var updateModel = command.LearningUpdateContext;
        var learnerModel = updateModel.Learner;

        var learner = await _learnerRepository.GetByUln(learnerModel.Uln);
        if (learner != null)
        {
            return learner;
        }

        var newLearner = _learnerFactory.CreateNew(
            learnerModel.Uln,
            learnerModel.DateOfBirth,
            learnerModel.FirstName,
            learnerModel.LastName,
            learnerModel.EmailAddress);

        await _learnerRepository.Add(newLearner);

        return newLearner;
    }

    private void UpdateFundingPlatformIfUnapproved(ApprenticeshipEpisodeDomainModel episode, bool isNewApprenticeshipLearner)
    {
        if (episode.IsApproved) return;

        episode.SetFundingPlatform(GetFundingPlatform(episode.Ukprn, episode.FirstPrice.StartDate, isNewApprenticeshipLearner));
    }

    // Copy of Earnings' opt-in rule (the payments opt-in list is a subset of the earnings opt-in list)
    private FundingPlatform GetFundingPlatform(long ukprn, DateTime startDate, bool isNewApprenticeshipLearner)
    {
        var isPaidByDas = isNewApprenticeshipLearner
            && startDate >= _optInConfiguration.StartDate
            && _optInConfiguration.PaymentsOptedInProviders.Contains(ukprn);

        return isPaidByDas ? FundingPlatform.DAS : FundingPlatform.SLD;
    }

    private async Task<CreateDraftApprenticeshipLearningCommandResult> CreateDraftLearning(
        CreateDraftApprenticeshipLearningCommand command,
        LearnerDomainModel learner,
        bool isNewApprenticeshipLearner)
    {
        var updateModel = command.LearningUpdateContext;
        var cost = updateModel.OnProgrammeDetails.Costs.OrderBy(c => c.FromDate).First(); //one cost for initial draft creation

        var learning = ApprenticeshipLearningDomainModel.CreateDraft(
            learner.Key,
            command.Ukprn,
            command.TrainingCode,
            new DraftApprenticeshipDetails
            {
                ApprovalsApprenticeshipId = updateModel.ApprovalsApprenticeshipId,
                LearnerRef = updateModel.LearnerRef,
                LearningType = updateModel.Delivery.LearningType.GetValueOrDefault(LearningType.Apprenticeship),
                FundingPlatform = GetFundingPlatform(command.Ukprn, cost.FromDate, isNewApprenticeshipLearner),
                Cost = cost,
                ExpectedEndDate = updateModel.OnProgrammeDetails.ExpectedEndDate,
                WithdrawalDate = updateModel.OnProgrammeDetails.WithdrawalDate,
                WithdrawalReason = updateModel.OnProgrammeDetails.WithdrawalReasonCode,
                CompletionDate = updateModel.Learning.CompletionDate?.Date,
                AchievementDate = updateModel.OnProgrammeDetails.AchievementDate,
                PauseDate = updateModel.OnProgrammeDetails.PauseDate,
                BreaksInLearning = updateModel.OnProgrammeDetails.BreaksInLearning,
                LearningSupport = updateModel.OnProgrammeDetails.LearningSupport,
                EnglishAndMathsCourses = updateModel.EnglishAndMathsCourses
            });

        // creating is not a change - only the learner side can report changes (e.g. personal details) here
        var changes = learner.Update(updateModel);

        if (changes.Any())
        {
            await _learnerRepository.Update(learner);
        }

        learning.AddEvent(ApprenticeshipLearningChangedEvent.From(learning, command.AcademicYear, ApprenticeshipLearningOperation.Created));

        await _apprenticeshipLearningRepository.Add(learning);

        return BuildResult(learning, learner, changes.Select(x => (UpdateLearnerResult.Change)x).ToList());
    }
}