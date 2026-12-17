using System.Diagnostics.CodeAnalysis;

namespace SFA.DAS.Learning.Queries.GetLearningsForOptOut;

public class GetLearningsForOptOutResponse(IEnumerable<LearningForOptOut> learnings)
{
    public IEnumerable<LearningForOptOut> Learnings { get; set; } = learnings;
}

[ExcludeFromCodeCoverage]
public class LearningForOptOut
{
    public Guid LearningKey { get; set; }
    public Guid LearnerKey { get; set; }
    public string LearnerRef { get; set; } = string.Empty;
}
