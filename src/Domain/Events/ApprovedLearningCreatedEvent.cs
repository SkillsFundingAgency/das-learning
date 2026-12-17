using SFA.DAS.Learning.Enums;

namespace SFA.DAS.Learning.Domain.Events
{
    /// <summary>
    /// Raised when an approved apprenticeship is created without a prior draft (the "legacy" route)
    /// </summary>
    public class ApprovedLearningCreatedEvent : IDomainEvent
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
        public List<EpisodePrice> Prices { get; set; } = new();

        public class EpisodePrice
        {
            public Guid Key { get; set; }
            public DateTime StartDate { get; set; }
            public DateTime EndDate { get; set; }
            public decimal? TrainingPrice { get; set; }
            public decimal? EndPointAssessmentPrice { get; set; }
            public decimal TotalPrice { get; set; }
        }
    }
}
