using SFA.DAS.Learning.DataAccess.Entities.Learning;
using SFA.DAS.Learning.Domain.Extensions;
using SFA.DAS.Learning.Enums;
using SFA.DAS.Learning.Models.UpdateModels;
using SFA.DAS.Learning.Models.UpdateModels.Shared;
using System.Collections.ObjectModel;

namespace SFA.DAS.Learning.Domain.Apprenticeship;

public abstract class EpisodeDomainModel
{
    public abstract Guid Key { get; }
    public abstract bool IsApproved { get; }
}

public class ApprenticeshipEpisodeDomainModel : EpisodeDomainModel
{
    private readonly DataAccess.Entities.Learning.ApprenticeshipEpisode _entity;
    private readonly List<EpisodePriceDomainModel> _episodePrices;
    private readonly List<EpisodeBreakInLearningDomainModel> _episodeBreaksInLearning;
    public override Guid Key => _entity.Key;
    public Guid LearningKey => _entity.LearningKey;
    public long ApprovalsApprenticeshipId => _entity.ApprovalsApprenticeshipId;
    public long Ukprn => _entity.Ukprn;
    public long? EmployerAccountId => _entity.EmployerAccountId;
    public long? FundingEmployerAccountId => _entity.FundingEmployerAccountId;
    public string LegalEntityName => _entity.LegalEntityName;
    public long? AccountLegalEntityId => _entity.AccountLegalEntityId;
    public string LearnerRef => _entity.LearnerRef;
    public override bool IsApproved => _entity.IsApproved;
    public DateTime? CompletionDate => _entity.CompletionDate;
    public DateTime? AchievementDate => _entity.AchievementDate;
    public bool PaymentsFrozen => _entity.PaymentsFrozen;
    public bool IsRemoved => _entity.IsRemoved;
    public bool FurtherApprovalNeeded => _entity.FurtherApprovalNeeded;
    public DateTime? WithdrawalDate => _entity.WithdrawalDate;
    public short? WithdrawalReason => _entity.WithdrawalReason;
    public DateTime? PauseDate => _entity.PauseDate;
    public bool ForceEarningsSync => _entity.ForceEarningsSync;
    public FundingPlatform FundingPlatform => _entity.FundingPlatform;
    public bool IsApprovedAndPaidByDas => IsApproved && FundingPlatform == FundingPlatform.DAS;
    public IReadOnlyCollection<ApprenticeshipLearningSupportDomainModel> LearningSupport => _entity.LearningSupport.SelectOrEmptyList(ApprenticeshipLearningSupportDomainModel.Get);
    public IReadOnlyCollection<EpisodeBreakInLearningDomainModel> EpisodeBreaksInLearning => _entity.BreaksInLearning.SelectOrEmptyList(EpisodeBreakInLearningDomainModel.Get);
    public IReadOnlyCollection<EpisodePriceDomainModel> EpisodePrices => new ReadOnlyCollection<EpisodePriceDomainModel>(_episodePrices);
    public List<EpisodePriceDomainModel> ActiveEpisodePrices => _episodePrices.ToList();
    public bool IsWithdrawnBackToStart => _entity.WithdrawalDate == FirstPrice.StartDate;
    public EmployerType EmployerType => _entity.EmployerType;
    public EpisodePriceDomainModel LatestPrice
    {
        get
        {
            var latestPrice = _episodePrices.MaxBy(x => x.StartDate);
            if (latestPrice == null)
            {
                throw new InvalidOperationException($"Unexpected error. {nameof(LatestPrice)} could not be found in the {nameof(ApprenticeshipEpisodeDomainModel)}.");
            }

            return latestPrice;
        }
    }

    public EpisodePriceDomainModel FirstPrice
    {
        get
        {
            var firstPrice = _episodePrices.MinBy(x => x.StartDate);
            if (firstPrice == null)
            {
                throw new InvalidOperationException($"Unexpected error. {nameof(FirstPrice)} could not be found in the {nameof(ApprenticeshipEpisodeDomainModel)}.");
            }

            return firstPrice;
        }
    }

    internal static ApprenticeshipEpisodeDomainModel New(
        Guid learningKey,
        long approvalsApprenticeshipId,
        long ukprn,
        long? employerAccountId,
        long? fundingEmployerAccountId,
        string legalEntityName,
        long? accountLegalEntityId,
        string learnerRef,
        EmployerType employerType,
        bool isApproved = false)
    {
        return new ApprenticeshipEpisodeDomainModel(new ApprenticeshipEpisode
        {
            Key = Guid.NewGuid(),
            LearningKey = learningKey,
            ApprovalsApprenticeshipId = approvalsApprenticeshipId,
            Ukprn = ukprn,
            EmployerAccountId = employerAccountId,
            FundingEmployerAccountId = fundingEmployerAccountId,
            LegalEntityName = legalEntityName,
            AccountLegalEntityId = accountLegalEntityId,
            LearnerRef = learnerRef,
            PaymentsFrozen = false,
            EmployerType = employerType,
            IsApproved = isApproved
        });
    }

    /// <summary>
    /// Creates an unapproved draft episode directly in its final state (no employer yet, so Levy by default).
    /// </summary>
    internal static ApprenticeshipEpisodeDomainModel NewDraft(Guid learningKey, long ukprn, DraftApprenticeshipDetails details)
    {
        var episodeKey = Guid.NewGuid();

        var price = EpisodePriceDomainModel.New(
            details.Cost.FromDate,
            details.ExpectedEndDate,
            details.Cost.TotalPrice,
            details.Cost.TrainingPrice,
            details.Cost.EpaoPrice,
            episodeKey);

        return new ApprenticeshipEpisodeDomainModel(new ApprenticeshipEpisode
        {
            Key = episodeKey,
            LearningKey = learningKey,
            ApprovalsApprenticeshipId = details.ApprovalsApprenticeshipId,
            Ukprn = ukprn,
            EmployerAccountId = null,
            FundingEmployerAccountId = null,
            LegalEntityName = string.Empty,
            AccountLegalEntityId = null,
            LearnerRef = details.LearnerRef,
            PaymentsFrozen = false,
            EmployerType = EmployerType.Levy,
            IsApproved = false,
            WithdrawalDate = details.WithdrawalDate,
            WithdrawalReason = details.WithdrawalReason,
            CompletionDate = details.CompletionDate,
            AchievementDate = details.AchievementDate,
            PauseDate = details.PauseDate,
            FundingPlatform = details.FundingPlatform,
            Prices = [price.GetEntity()],
            BreaksInLearning = details.BreaksInLearning.Select(b => new EpisodeBreakInLearning
            {
                Key = Guid.NewGuid(),
                EpisodeKey = episodeKey,
                StartDate = b.StartDate,
                EndDate = b.EndDate,
                PriorPeriodExpectedEndDate = b.PriorPeriodExpectedEndDate
            }).ToList(),
            LearningSupport = details.LearningSupport.Select(s => new ApprenticeshipLearningSupport
            {
                Key = Guid.NewGuid(),
                LearningKey = learningKey,
                EpisodeKey = episodeKey,
                StartDate = s.StartDate,
                EndDate = s.EndDate
            }).ToList()
        });
    }

    public void SetApprovalStatus(bool isApproved)
    {
        _entity.IsApproved = isApproved;
    }

    public void Approve(long employerAccountId, EmployerType employerType, long? fundingEmployerAccountId, string legalEntityName, long approvalsApprenticeshipId, long? accountLegalEntityId = null)
    {
        _entity.IsApproved = true;
        _entity.EmployerAccountId = employerAccountId;
        _entity.EmployerType = employerType;
        _entity.FundingEmployerAccountId = fundingEmployerAccountId;
        _entity.LegalEntityName = legalEntityName;
        _entity.ApprovalsApprenticeshipId = approvalsApprenticeshipId;
        _entity.AccountLegalEntityId = accountLegalEntityId;
    }

    public void SetFundingPlatform(FundingPlatform fundingPlatform)
    {
        _entity.FundingPlatform = fundingPlatform;
    }

    internal void UpdateCompletionDate(DateTime? completionDate)
    {
        _entity.CompletionDate = completionDate;
    }

    internal void SetFurtherApprovalNeeded(bool furtherApprovalNeeded)
    {
        _entity.FurtherApprovalNeeded = furtherApprovalNeeded;
    }

    internal void UpdateAchievementDate(DateTime? achievementDate)
    {
        _entity.AchievementDate = achievementDate;
    }

    internal void UpdateLearnerRef(string learnerRef)
    {
        _entity.LearnerRef = learnerRef;
    }

    internal void AddEpisodePrice(
        DateTime startDate,
        DateTime endDate,
        decimal totalPrice,
        decimal? trainingPrice,
        decimal? endpointAssessmentPrice)
    {
        var newEpisodePrice = EpisodePriceDomainModel.New(
            startDate,
            endDate,
            totalPrice,
            trainingPrice,
            endpointAssessmentPrice,
            _entity.Key);

        _episodePrices.Add(newEpisodePrice);
        _entity.Prices.Add(newEpisodePrice.GetEntity());
    }

    internal bool UpdatePricesIfChanged(List<Cost> costs)
    {
        var hasChanged = false;

        var existingPrices = _entity.Prices
            .OrderBy(x => x.StartDate)
            .ToList();

        var currentPlannedEndDate = existingPrices.LastOrDefault()?.EndDate ?? DateTime.MaxValue;

        var orderedCosts = costs.OrderBy(x => x.FromDate).ToList();
        var matchedStartDates = new HashSet<DateTime>();

        for (var i = 0; i < orderedCosts.Count; i++)
        {
            var cost = orderedCosts[i];
            var isLast = i == orderedCosts.Count - 1;
            var endDate = isLast ? currentPlannedEndDate : orderedCosts[i + 1].FromDate.AddDays(-1);

            var existing = existingPrices.FirstOrDefault(p =>
                p.StartDate == cost.FromDate);

            if (existing != null)
            {
                matchedStartDates.Add(existing.StartDate);

                if (cost.TrainingPrice != existing.TrainingPrice)
                {
                    existing.TrainingPrice = cost.TrainingPrice;
                    existing.TotalPrice = (existing.TrainingPrice ?? 0) + (existing.EndPointAssessmentPrice ?? 0);
                    hasChanged = true;
                }

                if (cost.EpaoPrice != existing.EndPointAssessmentPrice)
                {
                    existing.EndPointAssessmentPrice = cost.EpaoPrice;
                    existing.TotalPrice = (existing.TrainingPrice ?? 0) + (existing.EndPointAssessmentPrice ?? 0);
                    hasChanged = true;
                }

                if (existing.EndDate != endDate)
                {
                    //sync end date - this does not count as a change
                    //since it must just have been truncated by a subsequent change
                    existing.EndDate = endDate;
                }

                continue;
            }

            AddEpisodePrice(
                cost.FromDate,
                endDate,
                cost.TotalPrice,
                cost.TrainingPrice,
                cost.EpaoPrice);

            matchedStartDates.Add(cost.FromDate);
            hasChanged = true;
        }

        // Delete unmatched existing prices
        if (_entity.Prices.Any(x => !matchedStartDates.Contains(x.StartDate)))
        {
            _entity.Prices.RemoveAll(x => !matchedStartDates.Contains(x.StartDate));
            _episodePrices.RemoveAll(x => !matchedStartDates.Contains(x.StartDate));
            hasChanged = true;
        }

        return hasChanged;
    }

    internal bool UpdateExpectedEndDateIfChanged(DateTime expectedEndDate)
    {
        var existingPrices = _entity.Prices
            .OrderBy(x => x.StartDate)
            .ToList();

        var lastPrice = existingPrices.Last();

        if (lastPrice.EndDate == expectedEndDate)
        {
            return false;
        }

        lastPrice.EndDate = expectedEndDate;
        return true;
    }

    internal void UpdatePaymentStatus(bool isFrozen)
    {
        _entity.PaymentsFrozen = isFrozen;
    }

    /// <summary>
    /// Updates the learning support if there are differences and returns true. If no differences returns false.
    /// </summary>
    /// <param name="newLearningSupportDetails"></param>
    /// <returns></returns>
    internal bool UpdateLearningSupportIfChanged(List<LearningSupportDetails> newLearningSupportDetails)
    {
        var newLearningSupportRecordsAdded = false;

        //  Remove learning support that are no longer in the new list
        _entity.LearningSupport.RemoveWhere(x=> 
            !newLearningSupportDetails.Any(y => y.StartDate == x.StartDate && y.EndDate == x.EndDate),
            out var removedItems);

        //  Add Learning Support that are in the new list but not in the existing list
        foreach (var newLearningSupport in newLearningSupportDetails)
        {
            if (_entity.LearningSupport.All(x => x.StartDate != newLearningSupport.StartDate || x.EndDate != newLearningSupport.EndDate))
            {
                newLearningSupportRecordsAdded = true;

                _entity.LearningSupport.Add(new ApprenticeshipLearningSupport
                {
                    StartDate = newLearningSupport.StartDate,
                    EndDate = newLearningSupport.EndDate,
                    LearningKey = _entity.LearningKey,
                    EpisodeKey = _entity.Key,
                    Key = Guid.NewGuid()
                });
            }
        }

        return newLearningSupportRecordsAdded || removedItems.Count > 0;
    }

    /// <summary>
    /// Updates the breaks in learning if there are differences and returns true; if no differences returns false.
    /// </summary>
    /// <param name="newBreaksInLearning">The new breaks in learning</param>
    /// <returns>True if differences, otherwise false</returns>
    internal bool UpdateBreaksInLearningIfChanged(List<BreakInLearningUpdateDetails> newBreaksInLearning)
    {
        var changed = false;

        // Remove breaks in learning that are no longer in the new list
        _entity.BreaksInLearning.RemoveWhere(
            existing => !newBreaksInLearning.Any(newItem =>
                newItem.StartDate == existing.StartDate &&
                newItem.EndDate == existing.EndDate &&
                newItem.PriorPeriodExpectedEndDate == existing.PriorPeriodExpectedEndDate),
            out var removedItems);

        if (removedItems.Count > 0)
        {
            changed = true;
        }

        // Add or update breaks in learning
        foreach (var newBreak in newBreaksInLearning)
        {
            var existing = _entity.BreaksInLearning
                .SingleOrDefault(x => x.StartDate == newBreak.StartDate && x.EndDate == newBreak.EndDate);

            if (existing is null)
            {
                // New record
                _entity.BreaksInLearning.Add(new EpisodeBreakInLearning
                {
                    StartDate = newBreak.StartDate,
                    EndDate = newBreak.EndDate,
                    PriorPeriodExpectedEndDate = newBreak.PriorPeriodExpectedEndDate,
                    EpisodeKey = Key,
                    Key = Guid.NewGuid()
                });

                changed = true;
            }
            else if (existing.PriorPeriodExpectedEndDate != newBreak.PriorPeriodExpectedEndDate)
            {
                // Existing record, but PPEndDate changed
                existing.PriorPeriodExpectedEndDate = newBreak.PriorPeriodExpectedEndDate;
                changed = true;
            }
        }

        return changed;
    }

    public ApprenticeshipEpisode GetEntity()
    {
        return _entity;
    }

    public static ApprenticeshipEpisodeDomainModel Get(ApprenticeshipEpisode entity)
    {
        return new ApprenticeshipEpisodeDomainModel(entity);
    }

    internal void Withdraw(DateTime withdrawalDate, short? withdrawalReason)
    {
        _entity.WithdrawalDate = withdrawalDate;
        _entity.WithdrawalReason = withdrawalReason;
    }

    internal void ReverseWithdrawal()
    {
        _entity.WithdrawalDate = null;
        _entity.WithdrawalReason = null;
    }

    public void Remove()
    {
        _entity.IsRemoved = true;
    }

    public void Reinstate()
    {
        _entity.IsRemoved = false;
    }

    internal void SetPauseDate(DateTime? pauseDate)
    {
        _entity.PauseDate = pauseDate;
    }

    private ApprenticeshipEpisodeDomainModel(ApprenticeshipEpisode entity)
    {
        _entity = entity;
        _episodePrices = entity.Prices.Select(EpisodePriceDomainModel.Get).ToList();
        _episodeBreaksInLearning = entity.BreaksInLearning.Select(EpisodeBreakInLearningDomainModel.Get).ToList();
    }
}