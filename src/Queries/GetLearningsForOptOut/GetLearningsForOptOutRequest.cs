namespace SFA.DAS.Learning.Queries.GetLearningsForOptOut;

public class GetLearningsForOptOutRequest(long ukprn) : IQuery
{
    public long Ukprn { get; } = ukprn;
}
