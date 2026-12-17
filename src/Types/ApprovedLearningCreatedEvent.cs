using SFA.DAS.Learning.Enums;

namespace SFA.DAS.Learning.Types
{
    /// <summary>
    /// Published when an approved apprenticeship is created without a prior draft (the "legacy" route, where the learner
    /// is first known from the Approvals ApprenticeshipCreatedEvent), so that downstream services can start tracking it.
    /// </summary>
    public class ApprovedLearningCreatedEvent
    {
        public Guid LearningKey { get; set; }
        public Guid EpisodeKey { get; set; }
        public long ApprovalsApprenticeshipId { get; set; }
        public Guid LearnerKey { get; set; }
        public string LearnerRef { get; set; }
        public string Uln { get; set; }
        public DateTime DateOfBirth { get; set; }
        public long Ukprn { get; set; }
        public string TrainingCode { get; set; }
        public long EmployerAccountId { get; set; }
        public long FundingAccountId { get; set; }
        public string LegalEntityName { get; set; }
        public EmployerType EmployerType { get; set; }
        public List<LearningEpisodePrice> Prices { get; set; } = new();
    }
}
