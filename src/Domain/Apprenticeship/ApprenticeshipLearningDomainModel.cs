using SFA.DAS.Learning.Domain.Enums;
using SFA.DAS.Learning.Domain.Events;
using SFA.DAS.Learning.Domain.Extensions;
using SFA.DAS.Learning.Enums;
using SFA.DAS.Learning.Models.UpdateModels;
using SFA.DAS.Learning.Models.UpdateModels.Shared;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using ApprenticeshipLearningEntity = SFA.DAS.Learning.DataAccess.Entities.Learning.ApprenticeshipLearning;

namespace SFA.DAS.Learning.Domain.Apprenticeship;

public class ApprenticeshipLearningDomainModel : LearningDomainModel<ApprenticeshipLearningEntity>
{
    private readonly List<ApprenticeshipEpisodeDomainModel> _episodes;

    public Guid Key => _entity.Key;
    public DateTime? CompletionDate => LatestEpisode.CompletionDate;
    public DateTime? AchievementDate => LatestEpisode.AchievementDate;
    public string TrainingCode => _entity.TrainingCode;
    public string? TrainingCourseVersion => _entity.TrainingCourseVersion;
    public LearningType LearningType => _entity.LearningType;
    public IReadOnlyCollection<ApprenticeshipEpisodeDomainModel> Episodes => new ReadOnlyCollection<ApprenticeshipEpisodeDomainModel>(_episodes);
    public IReadOnlyCollection<EnglishAndMathsDomainModel> EnglishAndMathsCourses => new ReadOnlyCollection<EnglishAndMathsDomainModel>(_entity.EnglishAndMathsCourses.Select(EnglishAndMathsDomainModel.Get).ToList());
    public DateTime StartDate
    {
        get
        {
            var startDate = AllPrices.MinBy(x => x.StartDate)?.StartDate;
            if (startDate == null)
            {
                throw new InvalidOperationException($"Unexpected error. {nameof(StartDate)} could not be found in the {nameof(LearningDomainModel<ApprenticeshipLearningEntity>) }.");
            }

            return startDate.Value;
        }
    }

    public DateTime? EndDate => AllPrices.MaxBy(x => x.StartDate)?.EndDate;
    public IEnumerable<EpisodePriceDomainModel> AllPrices =>
        _episodes.SelectMany(x => x.EpisodePrices);
    public EpisodePriceDomainModel LatestPrice
    {
        get
        {
            var latestPrice = AllPrices.MaxBy(x => x.StartDate);
            if (latestPrice == null)
            {
                throw new InvalidOperationException($"Unexpected error. {nameof(LatestPrice)} could not be found in the {nameof(LearningDomainModel<ApprenticeshipLearningEntity>) }.");
            }

            return latestPrice;
        }
    }
    public ApprenticeshipEpisodeDomainModel LatestEpisode
    {
        get
        {
            var latestEpisode = _episodes.MaxBy(x => x.EpisodePrices.Max(y => y.StartDate));
            if (latestEpisode == null)
            {
                throw new InvalidOperationException($"Unexpected error. {nameof(LatestEpisode)} could not be found in the {nameof(LearningDomainModel<ApprenticeshipLearningEntity>) }.");
            }

            return latestEpisode;
        }
    }

    public int AgeAtStartOfLearning(LearnerModel learnerModel) => learnerModel.DateOfBirth.CalculateAgeAtDate(StartDate);

    public bool OverlapsAcademicYear(int academicYear){

        var dates = AcademicYearParser.ParseFrom(academicYear);
            return StartDate <= dates.End &&
        (!LatestEpisode.WithdrawalDate.HasValue || LatestEpisode.WithdrawalDate.Value >= dates.Start) &&
        (!CompletionDate.HasValue || CompletionDate.Value >= dates.Start);
    }
    internal static ApprenticeshipLearningDomainModel New(Guid learnerKey, string trainingCode, string? trainingCourseVersion = null, LearningType learningType = LearningType.Apprenticeship)
    {
        return new ApprenticeshipLearningDomainModel(new ApprenticeshipLearningEntity
        {
            Key = Guid.NewGuid(),
            LearnerKey = learnerKey,
            LearningType = learningType,
            TrainingCode = trainingCode,
            TrainingCourseVersion = trainingCourseVersion
        });
    }

    /// <summary>
    /// Creates an unapproved draft apprenticeship learning directly in its final state.
    /// Creating is not a change: no change events (withdrawn, end date changed...) are raised.
    /// </summary>
    public static ApprenticeshipLearningDomainModel CreateDraft(Guid learnerKey, long ukprn, string trainingCode, DraftApprenticeshipDetails details)
    {
        var learning = New(learnerKey, trainingCode, trainingCourseVersion: null, details.LearningType);

        learning.AddEpisode(ApprenticeshipEpisodeDomainModel.NewDraft(learning.Key, ukprn, details));

        foreach (var course in details.EnglishAndMathsCourses)
        {
            learning._entity.EnglishAndMathsCourses.Add(new EnglishAndMathsDomainModel(course, learning.Key).GetEntity());
        }

        return learning;
    }

    public static ApprenticeshipLearningDomainModel Get(ApprenticeshipLearningEntity entity)
    {
        return new ApprenticeshipLearningDomainModel(entity);
    }

    private ApprenticeshipLearningDomainModel(ApprenticeshipLearningEntity entity): base(entity)
    {
        _entity = entity;
        _episodes = entity.Episodes.Select(ApprenticeshipEpisodeDomainModel.Get).ToList();
    }

    public void AddEpisode(
        long approvalsApprenticeshipId,
        long ukprn,
        long? employerAccountId,
        DateTime startDate,
        DateTime endDate,
        decimal totalPrice,
        decimal? trainingPrice,
        decimal? endpointAssessmentPrice,
        long? transferSenderId,
        string legalEntityName,
        long? accountLegalEntityId,
        string learnerRef,
        EmployerType employerType,
        bool isApproved = false)
    {
        var episode = ApprenticeshipEpisodeDomainModel.New(
            _entity.Key,
            approvalsApprenticeshipId,
            ukprn,
            employerAccountId,
            transferSenderId,
            legalEntityName,
            accountLegalEntityId,
            learnerRef,
            employerType,
            isApproved);

        episode.AddEpisodePrice(
            startDate,
            endDate,
            totalPrice,
            trainingPrice,
            endpointAssessmentPrice);

        AddEpisode(episode);
    }

    private void AddEpisode(ApprenticeshipEpisodeDomainModel episode)
    {
        _episodes.Add(episode);
        _entity.Episodes.Add(episode.GetEntity());
    }

    public Learning.DataAccess.Entities.Learning.ApprenticeshipLearning GetEntity()
    {
        return _entity;
    }


    /// <summary>
    /// Every change made by the last call to <see cref="Update"/>, with old/new values and whether it requires approval
    /// where they apply (not persisted). The array returned by <see cref="Update"/> is the change types of this list.
    /// Distinct from the persisted FurtherApprovalNeeded flag on the episode, which stays set until it is cleared.
    /// </summary>
    public IReadOnlyList<LearningChange> ChangeDetails => _changeDetails;
    private List<LearningChange> _changeDetails = [];

    public LearningUpdateChanges[] Update(LearningUpdateContext updateContext)
    {
        var changes = new List<LearningChange>();

        ReinstateIfRemoved(changes);

        UpdateLearningType(updateContext);

        UpdateLearningDetails(updateContext, changes);

        UpdateEnglishAndMathsDetails(updateContext, changes);

        UpdateLearningSupport(updateContext, changes);

        UpdatePrices(updateContext, changes);

        UpdateExpectedEndDate(updateContext, changes);

        UpdateWithdrawalDate(updateContext, changes);

        UpdatePauseDate(updateContext, changes);

        UpdateBreaksInLearning(updateContext, changes);

        UpdateAchievementDate(updateContext, changes);

        UpdateLearnerRef(updateContext, changes);

        if (LatestEpisode.ForceEarningsSync)
            changes.Add(LearningUpdateChanges.ForceEarningsSync);

        _changeDetails = changes;

        return changes.Select(x => x.ChangeType).ToArray();
    }

    public void RemoveLearner()
    {
        var latestEpisode = LatestEpisode;
        latestEpisode.Remove();
        latestEpisode.UpdateLearningSupportIfChanged([]);
        latestEpisode.UpdateBreaksInLearningIfChanged([]);
        _entity.EnglishAndMathsCourses.Clear();

        if (!latestEpisode.IsApproved) return;

        AddEvent(new LearningRemovedEvent
        {
            LearningKey = Key,
            ApprenticeshipId = latestEpisode.ApprovalsApprenticeshipId
        });
    }

    private void ReinstateIfRemoved(List<LearningChange> changes)
    {
        var latestEpisode = LatestEpisode;
        
        if (!latestEpisode.IsRemoved) return;

        latestEpisode.Reinstate();

        AddEvent(new LearningReinstatedEvent
        {
            LearningKey = Key,
            ApprenticeshipId = latestEpisode.ApprovalsApprenticeshipId
        });

        changes.Add(LearningUpdateChanges.Reinstated);
    }

    public override bool ClearFurtherApprovalNeeded(Guid episodeKey)
    {
        var episode = _episodes.SingleOrDefault(x => x.Key == episodeKey);
        if (episode == null) return false;

        if (!episode.FurtherApprovalNeeded) return true;

        episode.SetFurtherApprovalNeeded(false);
        AddEvent(ApprenticeshipLearningChangedEvent.From(this, academicYear: null, ApprenticeshipLearningOperation.FurtherApproved));
        return true;
    }

    public void ApplyEmployerApproval(Guid episodeKey, IReadOnlyCollection<ApprovedChange> changes, IReadOnlyCollection<ApprovedPrice>? prices)
    {
        var episode = _episodes.Single(x => x.Key == episodeKey);

        ClearFurtherApprovalNeeded(episodeKey);

        AddEvent(new EmployerApprovalAppliedEvent
        {
            LearnerKey = LearnerKey,
            LearningKey = Key,
            EpisodeKey = episodeKey,
            LearnerRef = episode.LearnerRef,
            ApprenticeshipId = episode.ApprovalsApprenticeshipId,
            LearningType = LearningType,
            Changes = changes.ToList(),
            Prices = prices?.ToList() ?? []
        });
    }

    public override void Approve(ApproveLearningContext context)
        => Approve(context.EmployerAccountId, context.EmployerType, context.TransferSenderId, context.LegalEntityName, context.ApprovalsApprenticeshipId, context.AccountLegalEntityId, context.TrainingCourseVersion);

    public void Approve(long employerAccountId, EmployerType employerType, long? fundingEmployerAccountId, string legalEntityName, long approvalsApprenticeshipId, long? accountLegalEntityId = null, string? trainingCourseVersion = null)
    {
        var episode = LatestEpisode;
        episode.Approve(employerAccountId, employerType, fundingEmployerAccountId, legalEntityName, approvalsApprenticeshipId, accountLegalEntityId);
        _entity.TrainingCourseVersion = trainingCourseVersion;

        AddEvent(new LearningApprovedEvent
        {
            LearningKey = Key,
            EpisodeKey = episode.Key,
            ApprovalsApprenticeshipId = approvalsApprenticeshipId,
            EmployerAccountId = employerAccountId,
            FundingAccountId = fundingEmployerAccountId ?? employerAccountId,
            LearnerKey = _entity.LearnerKey,
            LearnerRef = episode.LearnerRef,
            EmployerType = employerType
        });

        AddEvent(ApprenticeshipLearningChangedEvent.From(this, academicYear: null, ApprenticeshipLearningOperation.Approved));
    }
        
    private void UpdateLearningType(LearningUpdateContext updateModel)
    {
        // Currently the LearningType is nullable from the outer api so we don't want to update 
        // the current LearningType with a null as the PUT doesn't necessarily need to include the LearningType.
        if (updateModel.Delivery.LearningType is null)
        {
            return;
        }

        _entity.LearningType = updateModel.Delivery.LearningType.Value;
    }

    private void UpdateLearningDetails(LearningUpdateContext updateModel, List<LearningChange> changes)
    {
        var latestEpisode = LatestEpisode;

        if (updateModel.Learning.CompletionDate?.Date != latestEpisode.CompletionDate?.Date)
        {
            latestEpisode.UpdateCompletionDate(updateModel.Learning.CompletionDate?.Date);
            changes.Add(LearningUpdateChanges.CompletionDate);
        }
    }

    private void UpdateEnglishAndMathsDetails(LearningUpdateContext updateModel, List<LearningChange> changes)
    {
        bool hasChanges = false;
        bool hasWithdrawalChanges = false;
        bool hasBreaksInLearningChanges = false;
        bool hasLearningSupportChanges = false;

        var existingCourses = EnglishAndMathsCourses;
        var courseKeysToKeep = new List<Guid>();

        foreach (var incomingCourse in updateModel.EnglishAndMathsCourses)
        {
            var existingCourse = existingCourses.SingleOrDefault(x => x.LearnAimRef.Trim() == incomingCourse.LearnAimRef.Trim());

            if (existingCourse != null)
            {
                courseKeysToKeep.Add(existingCourse.Key);
                hasChanges |= existingCourse.Update(incomingCourse);
                hasWithdrawalChanges |= existingCourse.UpdateWithdrawalDate(incomingCourse);
                hasBreaksInLearningChanges |= existingCourse.UpdateBreaksInLearningIfChanged(incomingCourse.BreaksInLearning);
                hasLearningSupportChanges |= existingCourse.UpdateLearningSupportIfChanged(incomingCourse.LearningSupport);
            }
            else
            {
                hasChanges = true;
                var newCourse = new EnglishAndMathsDomainModel(incomingCourse, _entity.Key);
                _entity.EnglishAndMathsCourses.Add(newCourse.GetEntity());
                if (newCourse.WithdrawalDate.HasValue) hasWithdrawalChanges = true;
                if (newCourse.LearningSupport.Any()) hasLearningSupportChanges = true;
                courseKeysToKeep.Add(newCourse.Key);
            }
        }

        var coursesToRemove = _entity.EnglishAndMathsCourses
            .Where(existing => !courseKeysToKeep.Contains(existing.Key))
            .ToList();

        foreach (var removed in coursesToRemove)
        {
            _entity.EnglishAndMathsCourses.Remove(removed);
            hasChanges = true;
        }

        if (hasChanges)
            changes.Add(LearningUpdateChanges.EnglishAndMaths);

        if (hasWithdrawalChanges)
            changes.Add(LearningUpdateChanges.EnglishAndMathsWithdrawal);

        if (hasBreaksInLearningChanges)
            changes.Add(LearningUpdateChanges.EnglishAndMathsBreaksInLearningUpdated);

        if (hasLearningSupportChanges)
            changes.Add(LearningUpdateChanges.EnglishAndMathsLearningSupport);
    }

    private void UpdateLearningSupport(LearningUpdateContext updateModel, List<LearningChange> changes)
    {
        var learningSupportHasChanged = LatestEpisode.UpdateLearningSupportIfChanged(updateModel.OnProgrammeDetails.LearningSupport);
        if (learningSupportHasChanged)
        {
            changes.Add(LearningUpdateChanges.OnprogrammeLearningSupport);
        }
    }

    private void UpdatePrices(LearningUpdateContext updateModel, List<LearningChange> changes)
    {
        var costs = updateModel.OnProgrammeDetails.Costs;

        // A start date change is reported in addition to Prices
        // This check must be done before the actual Price update is performed
        if (costs.Count > 0 && costs.Min(x => x.FromDate) != StartDate)
        {
            var requiresApproval = LatestEpisode.IsApprovedAndPaidByDas;

            changes.Add(new LearningChange(
                LearningUpdateChanges.StartDate,
                old: FormatDate(StartDate),
                @new: FormatDate(costs.Min(x => x.FromDate)),
                requiresApproval));

            if (requiresApproval)
            {
                LatestEpisode.SetFurtherApprovalNeeded(true);
            }
        }

        var previousPrices = PricesAsJson(); // Snapshot values before update
        var pricesBefore = LatestEpisode.EpisodePrices
            .Select(x => (x.StartDate, x.TrainingPrice, x.EndPointAssessmentPrice))
            .ToList();

        var hasChanged = LatestEpisode.UpdatePricesIfChanged(costs);

        if (hasChanged)
        {
            var requiresApproval = LatestEpisode.IsApprovedAndPaidByDas && PricesDifferIgnoringStartDate(pricesBefore, costs);

            changes.Add(new LearningChange(LearningUpdateChanges.Prices, old: previousPrices, @new: PricesAsJson(), requiresApproval));

            if (requiresApproval)
            {
                LatestEpisode.SetFurtherApprovalNeeded(true);
            }
        }
    }

    // The first price's FromDate is the start date, which is approved as a StartDate change instead
    private static bool PricesDifferIgnoringStartDate(
        List<(DateTime StartDate, decimal? TrainingPrice, decimal? EndPointAssessmentPrice)> before,
        List<Cost> after)
    {
        var beforeOrdered = before.OrderBy(x => x.StartDate).ToList();
        var afterOrdered = after.OrderBy(x => x.FromDate).ToList();

        if (beforeOrdered.Count != afterOrdered.Count) return true;

        for (var i = 0; i < beforeOrdered.Count; i++)
        {
            var previous = beforeOrdered[i];
            var current = afterOrdered[i];

            if (previous.TrainingPrice != current.TrainingPrice) return true;
            if (previous.EndPointAssessmentPrice != current.EpaoPrice) return true;
            if (i != 0 && previous.StartDate != current.FromDate) return true;
        }

        return false;
    }

    private JsonArray PricesAsJson() =>
        new(LatestEpisode.EpisodePrices
            .OrderBy(x => x.StartDate)
            .Select(price => (JsonNode)new JsonObject
            {
                ["startDate"] = FormatDate(price.StartDate),
                ["endDate"] = FormatDate(price.EndDate),
                ["trainingPrice"] = price.TrainingPrice,
                ["endPointAssessmentPrice"] = price.EndPointAssessmentPrice,
                ["totalPrice"] = price.TotalPrice
            })
            .ToArray());

    // Dates are held in change details as yyyy-MM-dd strings, the format Approvals expects
    private static JsonValue FormatDate(DateTime date) =>
        JsonValue.Create(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    private void UpdateExpectedEndDate(LearningUpdateContext updateModel, List<LearningChange> changes)
    {
        var previousExpectedEndDate = LatestEpisode.EpisodePrices.MaxBy(x => x.StartDate)!.EndDate;

        var hasChanged = LatestEpisode.UpdateExpectedEndDateIfChanged(updateModel.OnProgrammeDetails.ExpectedEndDate);

        if (hasChanged)
        {
            var requiresApproval = LatestEpisode.IsApprovedAndPaidByDas;

            changes.Add(new LearningChange(
                LearningUpdateChanges.ExpectedEndDate,
                old: FormatDate(previousExpectedEndDate),
                @new: FormatDate(updateModel.OnProgrammeDetails.ExpectedEndDate),
                requiresApproval));

            if (!requiresApproval) return;

            LatestEpisode.SetFurtherApprovalNeeded(true);

            var @event = new EndDateChangedEvent
            {
                ApprovalsApprenticeshipId = LatestEpisode.ApprovalsApprenticeshipId,
                LearningKey = Key,
                PlannedEndDate = EndDate.Value
            };

            AddEvent(@event);
        }
    }

    private void UpdateWithdrawalDate(LearningUpdateContext updateModel, List<LearningChange> changes)
    {
        var latestEpisode = LatestEpisode;

        if (updateModel.OnProgrammeDetails.WithdrawalDate.HasValue)
        {
            var withdrawalDateUnchanged = updateModel.OnProgrammeDetails.WithdrawalDate == latestEpisode.WithdrawalDate;
            var withdrawalReasonUnchanged = updateModel.OnProgrammeDetails.WithdrawalReasonCode == latestEpisode.WithdrawalReason;

            if (withdrawalDateUnchanged && withdrawalReasonUnchanged) return;

            latestEpisode.Withdraw(updateModel.OnProgrammeDetails.WithdrawalDate.Value, updateModel.OnProgrammeDetails.WithdrawalReasonCode);

            // a reason-only change must still update Approvals, but doesn't affect earnings, so it is reported separately
            changes.Add(withdrawalDateUnchanged ? LearningUpdateChanges.WithdrawalReasonChanged : LearningUpdateChanges.Withdrawal);

            if (!latestEpisode.IsApprovedAndPaidByDas) return;

            var @event = new LearningWithdrawnEvent
            {
                LearningKey = Key,
                ApprovalsApprenticeshipId = LatestEpisode.ApprovalsApprenticeshipId,
                LastDayOfLearning = updateModel.OnProgrammeDetails.WithdrawalDate.Value,
                WithdrawalReasonCode = updateModel.OnProgrammeDetails.WithdrawalReasonCode ?? 0,
                Created = DateTime.UtcNow,
                EmployerAccountId = LatestEpisode.EmployerAccountId ?? 0
            };

            AddEvent(@event);
        }
        else
        {
            if (!latestEpisode.WithdrawalDate.HasValue) return;

            latestEpisode.ReverseWithdrawal();
            changes.Add(LearningUpdateChanges.ReverseWithdrawal);

            if (!latestEpisode.IsApprovedAndPaidByDas) return;

            var @event = new WithdrawalRevertedEvent
            {
                LearningKey = Key,
                ApprovalsApprenticeshipId = LatestEpisode.ApprovalsApprenticeshipId
            };

            AddEvent(@event);
        }
    }

    private void UpdatePauseDate(LearningUpdateContext updateModel, List<LearningChange> changes)
    {
        var latestEpisode = LatestEpisode;

        if (updateModel.OnProgrammeDetails.PauseDate == latestEpisode.PauseDate) return;

        latestEpisode.SetPauseDate(updateModel.OnProgrammeDetails.PauseDate);

        if (updateModel.OnProgrammeDetails.PauseDate.HasValue)
        {
            changes.Add(LearningUpdateChanges.BreakInLearningStarted);
        }
        else
        {
            changes.Add(LearningUpdateChanges.BreakInLearningRemoved);
        }
    }

    private void UpdateBreaksInLearning(LearningUpdateContext updateModel, List<LearningChange> changes)
    {
        var breaksInLearningHaveChanged = LatestEpisode.UpdateBreaksInLearningIfChanged(updateModel.OnProgrammeDetails.BreaksInLearning);
        if (breaksInLearningHaveChanged)
        {
            changes.Add(LearningUpdateChanges.BreaksInLearningUpdated);
        }
    }

    private void UpdateAchievementDate(LearningUpdateContext updateContext, List<LearningChange> changes)
    {
        var latestEpisode = LatestEpisode;

        if(updateContext.OnProgrammeDetails.AchievementDate == latestEpisode.AchievementDate) return;

        latestEpisode.UpdateAchievementDate(updateContext.OnProgrammeDetails.AchievementDate);
        changes.Add(LearningUpdateChanges.AchievementDateChanged);
    }

    private void UpdateLearnerRef(LearningUpdateContext updateContext, List<LearningChange> changes)
    {
        var latestEpisode = LatestEpisode;

        if (string.IsNullOrWhiteSpace(updateContext.LearnerRef)
            || updateContext.LearnerRef.Equals(latestEpisode.LearnerRef, StringComparison.OrdinalIgnoreCase)) return;

        latestEpisode.UpdateLearnerRef(updateContext.LearnerRef);
        changes.Add(LearningUpdateChanges.LearnerRef);
    }

}