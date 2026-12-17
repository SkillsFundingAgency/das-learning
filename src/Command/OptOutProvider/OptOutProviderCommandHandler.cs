using Microsoft.Extensions.Logging;
using SFA.DAS.Learning.Domain.Repositories;

namespace SFA.DAS.Learning.Command.OptOutProvider;

/// <summary>
/// FLP-2287 option 1 spike: moves all of a provider's DAS-funded episodes to SLD, so Learning stops treating them as
/// approved-and-paid-by-DAS. Run after the provider's earnings have been removed from Earnings. Safe to re-run.
/// </summary>
public class OptOutProviderCommandHandler(
    IApprenticeshipLearningRepository learningRepository,
    ILogger<OptOutProviderCommandHandler> logger)
    : ICommandHandler<OptOutProviderCommand>
{
    public async Task Handle(OptOutProviderCommand command, CancellationToken cancellationToken = default)
    {
        var learnings = await learningRepository.GetAllDasFundedByUkprn(command.Ukprn);

        logger.LogInformation("Opting out provider {Ukprn}: {Count} DAS-funded learnings found", command.Ukprn, learnings.Count);

        foreach (var learning in learnings)
        {
            // TODO (FLP-2287): no domain event is raised, so no LearningHistory record is written for the funding platform change. Decide whether auditing needs one.
            learning.OptOutOfDasFunding(command.Ukprn);
            await learningRepository.Update(learning);
        }
    }
}
