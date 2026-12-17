namespace SFA.DAS.Learning.Command.OptOutProvider;

public class OptOutProviderCommand(long ukprn) : ICommand
{
    public long Ukprn { get; } = ukprn;
}
