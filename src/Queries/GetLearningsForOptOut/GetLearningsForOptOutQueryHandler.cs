using Microsoft.EntityFrameworkCore;
using SFA.DAS.Learning.DataAccess;
using SFA.DAS.Learning.Enums;

namespace SFA.DAS.Learning.Queries.GetLearningsForOptOut;

/// <summary>
/// Lists all of a provider's learnings, whatever the funding platform: Earnings may hold earnings for providers opted in to earnings only (FLP-2287 opt-out spike).
/// </summary>
public class GetLearningsForOptOutQueryHandler(LearningDataContext dbContext)
    : IQueryHandler<GetLearningsForOptOutRequest, GetLearningsForOptOutResponse>
{
    public async Task<GetLearningsForOptOutResponse> Handle(GetLearningsForOptOutRequest query, CancellationToken cancellationToken = default)
    {
        var learnings = await dbContext.ApprenticeshipLearningDbSet
            .Where(al => al.Episodes.Any(e => e.Ukprn == query.Ukprn))
            .Select(al => new LearningForOptOut
            {
                LearningKey = al.Key,
                LearnerKey = al.LearnerKey,
                // The same episode the remove flow reports the LearnerRef from (the latest)
                LearnerRef = al.Episodes
                    .Where(e => e.Ukprn == query.Ukprn)
                    .OrderByDescending(e => e.Prices.Max(p => p.StartDate))
                    .Select(e => e.LearnerRef)
                    .FirstOrDefault() ?? string.Empty
            })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new GetLearningsForOptOutResponse(learnings);
    }
}
