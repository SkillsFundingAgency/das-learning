using Microsoft.Extensions.Logging;
using SFA.DAS.Learning.Domain;
using SFA.DAS.Learning.Domain.Events;

namespace SFA.DAS.Learning.MessageHandlers;

public class ApprovedLearningCreatedEventHandler(IMessageSession messageSession, ILogger<ApprovedLearningCreatedEventHandler> logger) : IDomainEventHandler<ApprovedLearningCreatedEvent>
{
    public async Task Handle(ApprovedLearningCreatedEvent @event, CancellationToken cancellationToken = default(CancellationToken))
    {
        logger.LogInformation("Sending ApprovedLearningCreatedEvent for Learning {LearningKey}", @event.LearningKey);

        var message = new Types.ApprovedLearningCreatedEvent
        {
            LearningKey = @event.LearningKey,
            EpisodeKey = @event.EpisodeKey,
            ApprovalsApprenticeshipId = @event.ApprovalsApprenticeshipId,
            LearnerKey = @event.LearnerKey,
            LearnerRef = @event.LearnerRef,
            Uln = @event.Uln,
            DateOfBirth = @event.DateOfBirth,
            Ukprn = @event.Ukprn,
            TrainingCode = @event.TrainingCode,
            EmployerAccountId = @event.EmployerAccountId,
            FundingAccountId = @event.FundingAccountId,
            LegalEntityName = @event.LegalEntityName,
            EmployerType = @event.EmployerType,
            Prices = @event.Prices.Select(p => new Types.LearningEpisodePrice
            {
                Key = p.Key,
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                TrainingPrice = p.TrainingPrice,
                EndPointAssessmentPrice = p.EndPointAssessmentPrice,
                TotalPrice = p.TotalPrice
            }).ToList()
        };

        await messageSession.Publish(message, cancellationToken);
    }
}
