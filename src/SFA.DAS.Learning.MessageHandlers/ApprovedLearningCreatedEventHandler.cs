using Microsoft.Extensions.Logging;
using SFA.DAS.Learning.Domain;
using SFA.DAS.Learning.Domain.Events;

namespace SFA.DAS.Learning.MessageHandlers;

public class ApprovedLearningCreatedEventHandler(IMessageSession messageSession, ILogger<ApprovedLearningCreatedEventHandler> logger)
    : IDomainEventHandler<ApprovedLearningCreatedEvent>
{
    public async Task Handle(ApprovedLearningCreatedEvent @event, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Publishing ApprovedLearningCreatedEvent for learning {LearningKey}", @event.LearningKey);

        await messageSession.Publish(new Types.ApprovedLearningCreatedEvent
        {
            LearnerKey = @event.LearnerKey,
            LearningKey = @event.LearningKey,
            EpisodeKey = @event.EpisodeKey,
            ApprovalsApprenticeshipId = @event.ApprovalsApprenticeshipId,
            Uln = @event.Uln,
            DateOfBirth = @event.DateOfBirth,
            LearnerRef = @event.LearnerRef,
            Ukprn = @event.Ukprn,
            TrainingCode = @event.TrainingCode,
            EmployerAccountId = @event.EmployerAccountId,
            FundingAccountId = @event.FundingAccountId,
            LegalEntityName = @event.LegalEntityName,
            EmployerType = @event.EmployerType,
            Prices = @event.Prices,
            WithdrawalDate = @event.WithdrawalDate,
            CompletionDate = @event.CompletionDate,
            AchievementDate = @event.AchievementDate,
            PauseDate = @event.PauseDate,
            HasEHCP = @event.HasEHCP,
            IsCareLeaver = @event.IsCareLeaver,
            CareLeaverEmployerConsentGiven = @event.CareLeaverEmployerConsentGiven,
            BreaksInLearning = @event.BreaksInLearning
        }, cancellationToken);
    }
}
