using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Enums;
using SFA.DAS.Learning.Types;

namespace SFA.DAS.Learning.Domain.Events;

public class ApprovedLearningCreatedEvent : IDomainEvent
{
    public static ApprovedLearningCreatedEvent From(ApprenticeshipLearningDomainModel learning, ApprenticeshipEpisodeDomainModel episode, LearnerDomainModel learner)
    {
        var employerAccountId = episode.EmployerAccountId!.Value;

        return new ApprovedLearningCreatedEvent
        {
            LearnerKey = learner.Key,
            LearningKey = learning.Key,
            EpisodeKey = episode.Key,
            ApprovalsApprenticeshipId = episode.ApprovalsApprenticeshipId,
            Uln = learner.Uln,
            DateOfBirth = learner.DateOfBirth,
            LearnerRef = episode.LearnerRef,
            Ukprn = episode.Ukprn,
            TrainingCode = learning.TrainingCode,
            EmployerAccountId = employerAccountId,
            FundingAccountId = episode.FundingEmployerAccountId ?? employerAccountId,
            LegalEntityName = episode.LegalEntityName,
            EmployerType = episode.EmployerType,
            Prices = episode.EpisodePrices.Select(price => new LearningEpisodePrice
            {
                Key = price.Key,
                StartDate = price.StartDate,
                EndDate = price.EndDate,
                TrainingPrice = price.TrainingPrice,
                EndPointAssessmentPrice = price.EndPointAssessmentPrice,
                TotalPrice = price.TotalPrice
            }).ToList(),
            WithdrawalDate = episode.WithdrawalDate,
            CompletionDate = episode.CompletionDate,
            AchievementDate = episode.AchievementDate,
            PauseDate = episode.PauseDate,
            HasEHCP = learner.HasEHCP,
            IsCareLeaver = learner.IsCareLeaver,
            CareLeaverEmployerConsentGiven = learner.CareLeaverEmployerConsentGiven,
            BreaksInLearning = episode.EpisodeBreaksInLearning.Select(breakInLearning => new LearningEpisodeBreakInLearning
            {
                StartDate = breakInLearning.StartDate,
                EndDate = breakInLearning.EndDate,
                PriorPeriodExpectedEndDate = breakInLearning.PriorPeriodExpectedEndDate
            }).ToList()
        };
    }

    public Guid LearnerKey { get; set; }
    public Guid LearningKey { get; set; }
    public Guid EpisodeKey { get; set; }
    public long ApprovalsApprenticeshipId { get; set; }
    public string Uln { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string LearnerRef { get; set; } = string.Empty;
    public long Ukprn { get; set; }
    public string TrainingCode { get; set; } = string.Empty;
    public long EmployerAccountId { get; set; }
    public long FundingAccountId { get; set; }
    public string LegalEntityName { get; set; } = string.Empty;
    public EmployerType EmployerType { get; set; }
    public List<LearningEpisodePrice> Prices { get; set; } = [];
    public DateTime? WithdrawalDate { get; set; }
    public DateTime? CompletionDate { get; set; }
    public DateTime? AchievementDate { get; set; }
    public DateTime? PauseDate { get; set; }
    public bool HasEHCP { get; set; }
    public bool IsCareLeaver { get; set; }
    public bool CareLeaverEmployerConsentGiven { get; set; }
    public List<LearningEpisodeBreakInLearning> BreaksInLearning { get; set; } = [];
}
