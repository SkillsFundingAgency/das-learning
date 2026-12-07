using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using SFA.DAS.Learning.Command.UpdateLearner;
using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Domain.Events;
using SFA.DAS.Learning.Domain.Repositories;
using SFA.DAS.Learning.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;


namespace SFA.DAS.Learning.Command.UnitTests.UpdateLearner;

[TestFixture]
public class WhenUpdatingLearner
{
    private UpdateLearnerCommandHandler _commandHandler;
    private Mock<ILearnerRepository> _learnerRepository;
    private Mock<IApprenticeshipLearningRepository> _learningRepository;
    private Mock<ILogger<UpdateLearnerCommandHandler>> _logger;
    private Fixture _fixture;

    [SetUp]
    public void SetUp()
    {
        _learnerRepository = new Mock<ILearnerRepository>();
        _learningRepository = new Mock<IApprenticeshipLearningRepository>();
        _logger = new Mock<ILogger<UpdateLearnerCommandHandler>>();
        _commandHandler = new UpdateLearnerCommandHandler(_logger.Object, _learnerRepository.Object, _learningRepository.Object);
        _fixture = new Fixture();
    }

    private void SetupLearningLookup(UpdateLearnerCommand command, ApprenticeshipLearningDomainModel? learningDomainModel)
    {
        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(command.LearnerKey, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(learningDomainModel == null ? [] : [learningDomainModel]);
    }

    [Test]
    public async Task ThenTheLearnerIsUpdatedWithChanges()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().NotBeEmpty();
        result.LearningKey.Should().Be(learningDomainModel.Key);
        _learnerRepository.Verify(x => x.Update(learnerDomainModel), Times.Once);
        _learningRepository.Verify(x => x.Update(learningDomainModel), Times.Once);

        // Note this test works because the random generated domainModel will not match the random generated command.UpdateModel and at least
        // one change will be detected.
    }

    [Test]
    public async Task ThenAnApprenticeshipLearningChangedEventIsRaisedWithUpdatedOperationAndChanges()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        learningDomainModel.FlushEvents()
            .OfType<Domain.Events.ApprenticeshipLearningChangedEvent>()
            .Should()
            .ContainSingle(e => e.LearningKey == learningDomainModel.Key
                                 && e.AcademicYear == null
                                 && e.Operation == ApprenticeshipLearningOperation.Updated
                                 && e.Changes.SequenceEqual(result.Changes));
    }

    [Test]
    public async Task ThenAnApprenticeshipLearningChangedEventIsNotRaisedWhenThereAreNoChanges()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        command.UpdateModel.OnProgrammeDetails.LearningSupport.Clear();
        command.UpdateModel.EnglishAndMathsCourses.Clear();

        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var singleEpisode = _fixture.CreateEpisodeDomainModel(x => x.ForceEarningsSync = false);
        TestHelper.SetEpisode(learningDomainModel, singleEpisode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        _ = learningDomainModel.Update(command.UpdateModel);
        _ = learnerDomainModel.Update(command.UpdateModel);

        // Act
        await _commandHandler.Handle(command);

        // Assert
        learningDomainModel.FlushEvents().OfType<Domain.Events.ApprenticeshipLearningChangedEvent>().Should().BeEmpty();
    }

    [Test]
    public async Task ThenNoUpdateOccursIfThereAreNoChanges()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        command.UpdateModel.OnProgrammeDetails.LearningSupport.Clear();
        command.UpdateModel.EnglishAndMathsCourses.Clear();

        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        // Create a single episode
        var singleEpisode = _fixture.CreateEpisodeDomainModel(x => x.ForceEarningsSync = false);

        TestHelper.SetEpisode(learningDomainModel, singleEpisode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        _ = learningDomainModel.Update(command.UpdateModel);
        _ = learnerDomainModel.Update(command.UpdateModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().BeEmpty();

        // the first call is to make sure the data in the domain model is up to date before the update, that way there should be no changes detected
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ThenTheResultIncludesTheApprovalsApprenticeshipIdAndApprovalStateWhenThereAreChanges(bool isApproved)
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.IsRemoved = false;
            x.IsApproved = isApproved;
            x.ApprovalsApprenticeshipId = 12345;
        });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().NotBeEmpty();
        result.ApprovalsApprenticeshipId.Should().Be(12345);
        result.IsApproved.Should().Be(isApproved);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ThenTheResultReportsTheStartDateChangeAsNeedingApprovalOnlyForAnApprovedEpisode(bool isApproved)
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.IsRemoved = false;
            x.IsApproved = isApproved;
            x.FundingPlatform = FundingPlatform.DAS;
        });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().Contain(LearningUpdateChanges.StartDate);
        result.ChangeDetails.Single(x => x.ChangeType == LearningUpdateChanges.StartDate)
            .RequiresApproval.Should().Be(isApproved);
    }

    [Test]
    public async Task ThenTheResultChangesAreTheChangeTypesOfTheChangeDetailsIncludingTheLearnersChanges()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.ChangeDetails.Should().NotBeEmpty();
        result.Changes.Should().Equal(result.ChangeDetails.Select(x => x.ChangeType));
        result.ChangeDetails.Select(x => x.ChangeType)
            .Should().Contain(learningDomainModel.ChangeDetails.Select(x => x.ChangeType));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ThenTheResultIncludesTheApprovalsApprenticeshipIdAndApprovalStateWhenThereAreNoChanges(bool isApproved)
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        command.UpdateModel.OnProgrammeDetails.LearningSupport.Clear();
        command.UpdateModel.EnglishAndMathsCourses.Clear();

        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.IsRemoved = false;
            x.IsApproved = isApproved;
            x.ApprovalsApprenticeshipId = 12345;
            x.ForceEarningsSync = false;
        });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        _ = learningDomainModel.Update(command.UpdateModel);
        _ = learnerDomainModel.Update(command.UpdateModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().BeEmpty();
        result.ApprovalsApprenticeshipId.Should().Be(12345);
        result.IsApproved.Should().Be(isApproved);
        result.ChangeDetails.Should().BeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ThenTheResultIncludesWhetherTheEpisodeStillNeedsFurtherApprovalWhenThereAreNoChanges(bool furtherApprovalNeeded)
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        command.UpdateModel.OnProgrammeDetails.LearningSupport.Clear();
        command.UpdateModel.EnglishAndMathsCourses.Clear();

        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        // Unapproved, so that bringing the model up to date below does not itself set the flag
        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.IsRemoved = false;
            x.IsApproved = false;
            x.FurtherApprovalNeeded = furtherApprovalNeeded;
            x.ForceEarningsSync = false;
        });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        _ = learningDomainModel.Update(command.UpdateModel);
        _ = learnerDomainModel.Update(command.UpdateModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().BeEmpty();
        result.FurtherApprovalNeeded.Should().Be(furtherApprovalNeeded);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ThenTheResultIncludesWhetherTheEpisodeNeedsFurtherApprovalWhenThereAreChanges(bool isApproved)
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.IsRemoved = false;
            x.IsApproved = isApproved;
            x.FundingPlatform = FundingPlatform.DAS;
            x.FurtherApprovalNeeded = false;
        });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert: the start date change sets the flag on an approved episode only
        result.Changes.Should().Contain(LearningUpdateChanges.StartDate);
        result.FurtherApprovalNeeded.Should().Be(isApproved);
    }

    [Test]
    public async Task ThenTheResultIncludesTheEmployerDetailsWhenThereAreChanges()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.IsRemoved = false;
            x.IsApproved = true;
            x.EmployerAccountId = 1001;
            x.FundingEmployerAccountId = 2002;
            x.EmployerType = EmployerType.Levy;
        });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().NotBeEmpty();
        result.EmployerAccountId.Should().Be(1001);
        result.FundingAccountId.Should().Be(2002);
        result.EmployerType.Should().Be(EmployerType.Levy);
    }

    [Test]
    public async Task ThenTheResultFundingAccountIsTheEmployerAccountWhenThereIsNoFundingEmployerAccount()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.IsRemoved = false;
            x.IsApproved = true;
            x.EmployerAccountId = 1001;
            x.FundingEmployerAccountId = null;
        });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().NotBeEmpty();
        result.FundingAccountId.Should().Be(1001);
    }

    [TestCase(2002L, 2002L)]
    [TestCase(null, 1001L)]
    public async Task ThenTheResultIncludesTheEmployerDetailsWhenThereAreNoChanges(long? fundingEmployerAccountId, long expectedFundingAccountId)
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        command.UpdateModel.OnProgrammeDetails.LearningSupport.Clear();
        command.UpdateModel.EnglishAndMathsCourses.Clear();

        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        // Unapproved, so that bringing the model up to date below does not ask for further approval
        var episode = _fixture.CreateEpisodeDomainModel(x =>
        {
            x.IsRemoved = false;
            x.IsApproved = false;
            x.ForceEarningsSync = false;
            x.EmployerAccountId = 1001;
            x.FundingEmployerAccountId = fundingEmployerAccountId;
            x.EmployerType = EmployerType.Levy;
        });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        _ = learningDomainModel.Update(command.UpdateModel);
        _ = learnerDomainModel.Update(command.UpdateModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().BeEmpty();
        result.EmployerAccountId.Should().Be(1001);
        result.FundingAccountId.Should().Be(expectedFundingAccountId);
        result.EmployerType.Should().Be(EmployerType.Levy);
    }

    [Test]
    public async Task ThenTheResultIncludesTheLearningTypeSuppliedOnTheUpdateWhenThereAreChanges()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        command.UpdateModel.Delivery.LearningType = LearningType.FoundationApprenticeship;

        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().NotBeEmpty();
        result.LearningType.Should().Be(LearningType.FoundationApprenticeship);
    }

    [Test]
    public async Task ThenTheResultIncludesTheStoredLearningTypeWhenTheUpdateDoesNotSupplyOne()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        command.UpdateModel.Delivery.LearningType = null;

        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();
        var storedLearningType = learningDomainModel.LearningType;

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.LearningType.Should().Be(storedLearningType);
    }

    [Test]
    public async Task ThenTheResultIncludesTheLearningTypeWhenThereAreNoChanges()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        command.UpdateModel.OnProgrammeDetails.LearningSupport.Clear();
        command.UpdateModel.EnglishAndMathsCourses.Clear();
        command.UpdateModel.Delivery.LearningType = LearningType.FoundationApprenticeship;

        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var episode = _fixture.CreateEpisodeDomainModel(x => { x.IsRemoved = false; x.ForceEarningsSync = false; });
        TestHelper.SetEpisode(learningDomainModel, episode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        _ = learningDomainModel.Update(command.UpdateModel);
        _ = learnerDomainModel.Update(command.UpdateModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().BeEmpty();
        result.LearningType.Should().Be(LearningType.FoundationApprenticeship);
    }

    [Test]
    public async Task ThenARemovedApprenticeshipIsReinstatedOnUpdate()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var removedEpisode = _fixture.CreateEpisodeDomainModel(x => x.IsRemoved = true);
        TestHelper.SetEpisode(learningDomainModel, removedEpisode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().Contain(LearningUpdateChanges.Reinstated);
        learningDomainModel.LatestEpisode.IsRemoved.Should().BeFalse();
        learningDomainModel.FlushEvents().OfType<LearningReinstatedEvent>().Should().ContainSingle(e =>
            e.LearningKey == learningDomainModel.Key &&
            e.ApprenticeshipId == removedEpisode.ApprovalsApprenticeshipId);
    }

    [Test]
    public async Task ThenAnUpdateOnANonRemovedApprenticeshipDoesNotReinstate()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var learnerDomainModel = _fixture.Create<LearnerDomainModel>();
        var learningDomainModel = _fixture.Create<ApprenticeshipLearningDomainModel>();

        var activeEpisode = _fixture.CreateEpisodeDomainModel(x => x.IsRemoved = false);
        TestHelper.SetEpisode(learningDomainModel, activeEpisode);

        _learnerRepository.Setup(x => x.Get(learningDomainModel.LearnerKey))
            .ReturnsAsync(learnerDomainModel);
        SetupLearningLookup(command, learningDomainModel);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().NotContain(LearningUpdateChanges.Reinstated);
        learningDomainModel.FlushEvents().OfType<LearningReinstatedEvent>().Should().BeEmpty();
    }

    [Test]
    public void ThenAnExceptionIsThrownIfTheLearnerIsNotFound()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        SetupLearningLookup(command, null);

        // Act & Assert
        var ex = Assert.ThrowsAsync<KeyNotFoundException>(() => _commandHandler.Handle(command));
        Assert.That(ex!.Message, Is.EqualTo($"Learning for learner key {command.LearnerKey} not found."));
    }

    [Test]
    public async Task ThenTheUpdateIsSilentlyIgnoredIfMoreThanOneMatchingLearningIsFound()
    {
        // Arrange
        var command = _fixture.Create<UpdateLearnerCommand>();
        var firstLearning = _fixture.Create<ApprenticeshipLearningDomainModel>();
        var secondLearning = _fixture.Create<ApprenticeshipLearningDomainModel>();

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(command.LearnerKey, command.Ukprn, command.TrainingCode))
            .ReturnsAsync([firstLearning, secondLearning]);

        // Act
        var result = await _commandHandler.Handle(command);

        // Assert
        result.Changes.Should().BeEmpty();
        result.LearningKey.Should().Be(Guid.Empty);
        result.LearningEpisodeKey.Should().Be(Guid.Empty);
        _learnerRepository.Verify(x => x.Update(It.IsAny<LearnerDomainModel>()), Times.Never);
        _learningRepository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never);
    }
}
