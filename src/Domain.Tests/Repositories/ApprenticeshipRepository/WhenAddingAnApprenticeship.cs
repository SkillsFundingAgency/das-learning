using SFA.DAS.Learning.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AutoFixture;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using SFA.DAS.Learning.DataAccess;
using SFA.DAS.Learning.DataAccess.Entities.Learning;
using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Domain.Factories;
using SFA.DAS.Learning.Domain.Repositories;
using SFA.DAS.Learning.TestHelpers;
using SFA.DAS.Learning.TestHelpers.AutoFixture.Customizations;

namespace SFA.DAS.Learning.Domain.UnitTests.Repositories.ApprenticeshipRepository;

public class WhenAddingAnApprenticeship
{
    private ApprenticeshipLearningRepository _sut;
    private Fixture _fixture;
    private LearningDataContext _dbContext;
    private Mock<IApprenticeshipLearningFactory> _apprenticeshipFactory;

    [SetUp]
    public void Arrange()
    {
        _fixture = new Fixture();
        _fixture.Customize(new ApprenticeshipCustomization());
    }

    [TearDown]
    public void CleanUp()
    {
        _dbContext.Dispose();
    }

    [Test]
    public async Task ThenApprenticeshipAddedToDataStore()
    {
        // Arrange
        var apprenticeship = _fixture.Create<ApprenticeshipLearningDomainModel>();
        SetUpApprenticeshipRepository();

        // Act
        await _sut.Add(apprenticeship);
        await _dbContext.SaveChangesAsync();

        // Assert
        _dbContext.ApprenticeshipLearningDbSet.Count().Should().Be(1);

        var storedApprenticeship = _dbContext.ApprenticeshipLearningDbSet.Single();
        var expectedModel = apprenticeship.GetEntity();

        expectedModel.Should().BeEquivalentTo(storedApprenticeship);
    }

    [Test]
    public async Task ThenEpisodeAddedToDataStore()
    {
        // Arrange
        var apprenticeship = _fixture.Create<ApprenticeshipLearningDomainModel>();
        SetUpApprenticeshipRepository();
        var episodePrice = _fixture.Build<EpisodePrice>().Create();
        var episode = ApprenticeshipEpisodeDomainModel.Get(_fixture.Build<ApprenticeshipEpisode>()
            .With(x => x.Prices, new List<EpisodePrice>(){ episodePrice })
            .With(x => x.PaymentsFrozen, false)
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.WithdrawalReason, (short?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.FurtherApprovalNeeded, false)
            .With(x => x.ForceEarningsSync, false)
            .With(x => x.FundingPlatform, FundingPlatform.SLD)
            .Create());

        apprenticeship.AddEpisode(
            episode.ApprovalsApprenticeshipId,
            episode.Ukprn,
            episode.EmployerAccountId,
            episodePrice.StartDate,
            episodePrice.EndDate,
            episodePrice.TotalPrice,
            episodePrice.TrainingPrice,
            episodePrice.EndPointAssessmentPrice,
            episode.FundingEmployerAccountId,
            episode.LegalEntityName,
            episode.AccountLegalEntityId,
            episode.LearnerRef,
            episode.EmployerType,
            episode.IsApproved);

        // Act
        await _sut.Add(apprenticeship);
        await _dbContext.SaveChangesAsync();

        // Assert
        _dbContext.Episodes.Count().Should().Be(1);
        var storedEpisode = _dbContext.Episodes.Single();
        storedEpisode.Should().BeEquivalentTo(episode, x => x
            .Excluding(y => y.Key)
            .Excluding(y => y.LearningKey)
            .Excluding(y => y.LatestPrice)
            .Excluding(y => y.EpisodePrices)
            .Excluding(y => y.FirstPrice)
            .Excluding(y => y.ActiveEpisodePrices)
            .Excluding(y => y.IsWithdrawnBackToStart)
            .Excluding(y => y.IsPaidByDas)
            .Excluding(y => y.IsApprovedAndPaidByDas)
            .Excluding(y => y.LearningSupport)
            .Excluding(y => y.IsRemoved)
            .Excluding(y => y.CompletionDate)
            .Excluding(y => y.AchievementDate)
            .Excluding(y => y.EpisodeBreaksInLearning));
        storedEpisode.LearningKey.Should().Be(apprenticeship.Key);
    }

    private void SetUpApprenticeshipRepository()
    {
        _apprenticeshipFactory = new Mock<IApprenticeshipLearningFactory>();
        _dbContext = InMemoryDbContextCreator.SetUpInMemoryDbContext();
        _sut = new ApprenticeshipLearningRepository(new Lazy<LearningDataContext>(_dbContext),
            _apprenticeshipFactory.Object, new Mock<IUnitOfWork>().Object);
    }
}
