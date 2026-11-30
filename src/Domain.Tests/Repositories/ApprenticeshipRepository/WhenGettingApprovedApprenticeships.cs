using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;
using SFA.DAS.Learning.DataAccess;
using SFA.DAS.Learning.DataAccess.Entities.Learning;
using SFA.DAS.Learning.Domain.Factories;
using SFA.DAS.Learning.Domain.Repositories;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SFA.DAS.Learning.Domain.UnitTests.Repositories.ApprenticeshipRepository;

[TestFixture]
public class WhenGettingApprovedApprenticeships
{
    private const string Uln = "44444444";
    private const long ApprovalsApprenticeshipId = 1234;
    private readonly Guid _learnerKey = Guid.NewGuid();
    private DbContextOptions<LearningDataContext> _options = null!;
    private LearningDataContext _dbContext = null!;
    private ApprenticeshipLearningRepository _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _options = new DbContextOptionsBuilder<LearningDataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using (var seedContext = new LearningDataContext(_options))
        {
            seedContext.LearnersDbSet.Add(new Learner { Key = _learnerKey, Uln = Uln, FirstName = "Alex", LastName = "Jones" });
            seedContext.SaveChanges();
        }

        _dbContext = new LearningDataContext(_options);
        _sut = new ApprenticeshipLearningRepository(new Lazy<LearningDataContext>(() => _dbContext), new ApprenticeshipLearningFactory(), Mock.Of<IUnitOfWork>());
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    [Test]
    public async Task ThenAnApprovedApprenticeshipIsReturnedWithItsPricesAndBreaksInLearning()
    {
        var key = Seed(_learnerKey, ApprovalsApprenticeshipId, isApproved: true);

        var result = await _sut.GetApproved(Uln, ApprovalsApprenticeshipId);

        var learning = result.Should().ContainSingle().Subject;
        learning.Key.Should().Be(key);
        learning.LatestEpisode.EpisodePrices.Should().ContainSingle();
        learning.LatestEpisode.EpisodeBreaksInLearning.Should().ContainSingle();
    }

    [Test]
    public async Task ThenEveryDuplicateIsReturned()
    {
        var first = Seed(_learnerKey, ApprovalsApprenticeshipId, isApproved: true);
        var second = Seed(_learnerKey, ApprovalsApprenticeshipId, isApproved: true);

        var result = await _sut.GetApproved(Uln, ApprovalsApprenticeshipId);

        result.Select(x => x.Key).Should().BeEquivalentTo([first, second]);
    }

    [Test]
    public async Task ThenOthersAreNotReturned()
    {
        Seed(_learnerKey, ApprovalsApprenticeshipId, isApproved: false);
        Seed(_learnerKey, 5678, isApproved: true);
        Seed(Guid.NewGuid(), ApprovalsApprenticeshipId, isApproved: true);

        var result = await _sut.GetApproved(Uln, ApprovalsApprenticeshipId);

        result.Should().BeEmpty();
    }

    [Test]
    public async Task AndTheLearnerDoesNotExist_ThenNothingIsReturned()
    {
        Seed(_learnerKey, ApprovalsApprenticeshipId, isApproved: true);

        var result = await _sut.GetApproved("55555555", ApprovalsApprenticeshipId);

        result.Should().BeEmpty();
    }

    private Guid Seed(Guid learnerKey, long approvalsApprenticeshipId, bool isApproved)
    {
        var learning = new DataAccess.Entities.Learning.ApprenticeshipLearning { Key = Guid.NewGuid(), LearnerKey = learnerKey, TrainingCode = "21" };
        var episodeKey = Guid.NewGuid();

        learning.Episodes.Add(new ApprenticeshipEpisode
        {
            Key = episodeKey,
            ApprovalsApprenticeshipId = approvalsApprenticeshipId,
            IsApproved = isApproved,
            LegalEntityName = string.Empty,
            Prices = [new EpisodePrice { Key = Guid.NewGuid(), EpisodeKey = episodeKey, StartDate = new DateTime(2026, 10, 1), EndDate = new DateTime(2027, 9, 30) }],
            BreaksInLearning = [new EpisodeBreakInLearning { Key = Guid.NewGuid(), EpisodeKey = episodeKey, StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2026, 11, 30) }]
        });

        using var seedContext = new LearningDataContext(_options);
        seedContext.ApprenticeshipLearningDbSet.Add(learning);
        seedContext.SaveChanges();

        return learning.Key;
    }
}
