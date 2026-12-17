using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using SFA.DAS.Learning.Command.OptOutProvider;
using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Domain.Repositories;
using SFA.DAS.Learning.Enums;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SFA.DAS.Learning.Command.UnitTests.OptOutProvider;

[TestFixture]
public class WhenOptingOutProvider
{
    private const long Ukprn = 10005088;
    private Mock<IApprenticeshipLearningRepository> _repository = null!;
    private OptOutProviderCommandHandler _handler = null!;
    private Fixture _fixture = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
        _repository = new Mock<IApprenticeshipLearningRepository>();
        _handler = new OptOutProviderCommandHandler(_repository.Object, Mock.Of<ILogger<OptOutProviderCommandHandler>>());
    }

    private ApprenticeshipLearningDomainModel CreateLearning(FundingPlatform platform, long ukprn = Ukprn)
    {
        var learning = _fixture.Create<ApprenticeshipLearningDomainModel>();
        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.Ukprn = ukprn;
            x.FundingPlatform = platform;
            x.IsApproved = true;
        });
        TestHelper.SetEpisode(learning, episode);
        return learning;
    }

    [Test]
    public async Task ThenDasFundedEpisodesForTheProviderMoveToSld()
    {
        var learnings = new List<ApprenticeshipLearningDomainModel> { CreateLearning(FundingPlatform.DAS), CreateLearning(FundingPlatform.DAS) };
        _repository.Setup(x => x.GetAllDasFundedByUkprn(Ukprn)).ReturnsAsync(learnings);

        await _handler.Handle(new OptOutProviderCommand(Ukprn));

        learnings.SelectMany(l => l.Episodes).Should().OnlyContain(e => e.FundingPlatform == FundingPlatform.SLD);
        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Exactly(2));
    }

    [Test]
    public async Task ThenEpisodesForOtherProvidersAreLeftAlone()
    {
        var other = CreateLearning(FundingPlatform.DAS, ukprn: Ukprn + 1);
        _repository.Setup(x => x.GetAllDasFundedByUkprn(Ukprn)).ReturnsAsync([other]);

        await _handler.Handle(new OptOutProviderCommand(Ukprn));

        other.Episodes.Should().OnlyContain(e => e.FundingPlatform == FundingPlatform.DAS);
    }

    [Test]
    public async Task ThenNothingIsUpdatedWhenThereAreNoLearningForOptOuts()
    {
        _repository.Setup(x => x.GetAllDasFundedByUkprn(Ukprn)).ReturnsAsync([]);

        await _handler.Handle(new OptOutProviderCommand(Ukprn));

        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never);
    }
}
