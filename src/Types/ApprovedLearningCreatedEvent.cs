using SFA.DAS.Learning.Enums;

namespace SFA.DAS.Learning.Types;

public class ApprovedLearningCreatedEvent
{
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
    public List<LearningEpisodePrice> Prices { get; set; } = new();
    public DateTime? WithdrawalDate { get; set; }
    public DateTime? CompletionDate { get; set; }
    public DateTime? AchievementDate { get; set; }
    public DateTime? PauseDate { get; set; }
    public bool HasEHCP { get; set; }
    public bool IsCareLeaver { get; set; }
    public bool CareLeaverEmployerConsentGiven { get; set; }
    public List<LearningEpisodeBreakInLearning> BreaksInLearning { get; set; } = new();
}
