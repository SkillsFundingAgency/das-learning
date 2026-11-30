using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using SFA.DAS.Learning.Command.AddLearning;
using SFA.DAS.Learning.DataAccess.Entities.Learning;
using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Domain.Factories;
using SFA.DAS.Learning.Domain.Repositories;
using SFA.DAS.Learning.Domain.Services;
using SFA.DAS.Learning.Enums;
using SFA.DAS.Learning.TestHelpers.AutoFixture.Customizations;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SFA.DAS.Learning.Command.UnitTests.AddApproval;

[TestFixture]
public class WhenAnAddApprenticeshipCommandIsSent
{
    private AddLearningCommandHandler _commandHandler = null!;
    private Mock<ILearningService> _learningService = null!;
    private Mock<ILearnerFactory> _learnerFactory = null!;
    private Mock<IApprenticeshipLearningFactory> _apprenticeshipFactory = null!;
    private Mock<ILearnerRepository> _learnerRepository = null!;
    private Mock<IApprenticeshipLearningRepository> _apprenticeshipLearningRepository = null!;
    private Mock<ILogger<AddLearningCommandHandler>> _logger = null!;
    private Fixture _fixture = null!;

    [SetUp]
    public void SetUp()
    {
        _learningService = new Mock<ILearningService>();
        _learnerFactory = new Mock<ILearnerFactory>();
        _apprenticeshipFactory = new Mock<IApprenticeshipLearningFactory>();
        _learnerRepository = new Mock<ILearnerRepository>();
        _apprenticeshipLearningRepository = new Mock<IApprenticeshipLearningRepository>();
        _apprenticeshipLearningRepository.Setup(x => x.GetApproved(It.IsAny<string>(), It.IsAny<long>())).ReturnsAsync([]);
        _logger = new Mock<ILogger<AddLearningCommandHandler>>();
        _commandHandler = new AddLearningCommandHandler(
            _learningService.Object,
            _learnerFactory.Object,
            _apprenticeshipFactory.Object, 
            _learnerRepository.Object,
            _apprenticeshipLearningRepository.Object,
            _logger.Object);

        _fixture = new Fixture();
        _fixture.Customize(new ApprenticeshipCustomization());
    }

    [Test]
	public async Task WhenAnUnapprovedApprenticeshipAlreadyExistsThenItIsApprovedNotCreatedAgain()
    {
        var command = _fixture.Create<AddLearningCommand>();
        var apprenticeship = _fixture.Create<ApprenticeshipLearningDomainModel>();
        TestHelper.SetEpisode(apprenticeship, _fixture.CreateEpisodeDomainModel());

        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, LearningType.Apprenticeship, command.ApprovalsApprenticeshipId, It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(apprenticeship);

        await _commandHandler.Handle(command);

        _learningService.Verify(x => x.AddLearning(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never());
        _learningService.Verify(x => x.UpdateLearning(apprenticeship), Times.Once);

        apprenticeship.LatestEpisode.IsApproved.Should().BeTrue();
        apprenticeship.LatestEpisode.EmployerAccountId.Should().Be(command.EmployerAccountId);
        apprenticeship.LatestEpisode.EmployerType.Should().Be(command.EmployerType);
        apprenticeship.LatestEpisode.FundingEmployerAccountId.Should().Be(command.TransferSenderId);
        apprenticeship.LatestEpisode.LegalEntityName.Should().Be(command.LegalEntityName);
        apprenticeship.LatestEpisode.ApprovalsApprenticeshipId.Should().Be(command.ApprovalsApprenticeshipId);
        apprenticeship.LatestEpisode.AccountLegalEntityId.Should().Be(command.AccountLegalEntityId);
        apprenticeship.TrainingCourseVersion.Should().Be(command.TrainingCourseVersion);

        apprenticeship
            .FlushEvents()
            .OfType<Domain.Events.LearningApprovedEvent>()
            .Should()
            .ContainSingle(e => e.LearningKey == apprenticeship.Key
                                && e.EpisodeKey == apprenticeship.LatestEpisode.Key
                                && e.ApprovalsApprenticeshipId == command.ApprovalsApprenticeshipId
                                && e.EmployerAccountId == command.EmployerAccountId
                                && e.FundingAccountId == (command.TransferSenderId ?? command.EmployerAccountId)
                                && e.LearnerKey == apprenticeship.LearnerKey
                                && e.EmployerType == command.EmployerType);
    }

    [Test]
    public async Task ThenAnEpisodeIsCreated()
    {
        var command = _fixture.Create<AddLearningCommand>();
        var trainingCodeInt = _fixture.Create<int>();
        command.TrainingCode = trainingCodeInt.ToString();
        var apprenticeship = _fixture.Create<ApprenticeshipLearningDomainModel>();
        var learner = _fixture.Create<LearnerDomainModel>();

        _learnerFactory.Setup(x => x.CreateNew(command.Uln, command.DateOfBirth, command.FirstName, command.LastName, null)).Returns(learner);
        _apprenticeshipFactory.Setup(x => x.CreateNew(learner.Key, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<LearningType>())).Returns(apprenticeship);
        
        await _commandHandler.Handle(command);

        _learningService.Verify(x => x.AddLearning(It.Is<ApprenticeshipLearningDomainModel>(y => y.GetEntity().Episodes.Count == 1)));
        _learningService.Verify(x => x.AddLearning(It.Is<ApprenticeshipLearningDomainModel>(y => y.GetEntity().Episodes.Single().Prices.Count == 1)));
    }

    [Test]
    public async Task AndNoActualStartDateSet_ThenEpisodeIsCreatedUsingPlannedStartDate()
    {
        var command = _fixture.Create<AddLearningCommand>();
        var trainingCodeInt = _fixture.Create<int>();
        command.TrainingCode = trainingCodeInt.ToString();
        var apprenticeship = _fixture.Create<ApprenticeshipLearningDomainModel>();
        command.ActualStartDate = null;

        var learner = _fixture.Create<LearnerDomainModel>();

        _learnerFactory.Setup(x => x.CreateNew(command.Uln, command.DateOfBirth, command.FirstName, command.LastName, null)).Returns(learner);
        _apprenticeshipFactory.Setup(x => x.CreateNew(learner.Key, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<LearningType>())).Returns(apprenticeship);

        await _commandHandler.Handle(command);

        _learningService.Verify(x => x.AddLearning(It.Is<ApprenticeshipLearningDomainModel>(y => y.GetEntity().Episodes.Single().Prices.Single().StartDate == command.PlannedStartDate)));
    }
	
	[Test]
    public async Task ThenAnApprenticeshipLearningChangedEventIsRaisedWithCreatedOperation()
    {
        // Arrange
        var command = _fixture.Create<AddLearningCommand>();
        var trainingCodeInt = _fixture.Create<int>();
        command.TrainingCode = trainingCodeInt.ToString();
        var apprenticeship = _fixture.Create<ApprenticeshipLearningDomainModel>();
        var learner = _fixture.Create<LearnerDomainModel>();

        _learnerFactory.Setup(x => x.CreateNew(command.Uln, command.DateOfBirth, command.FirstName, command.LastName, null)).Returns(learner);
        _apprenticeshipFactory.Setup(x => x.CreateNew(learner.Key, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<LearningType>())).Returns(apprenticeship);

        // Act
        await _commandHandler.Handle(command);

        // Assert
        apprenticeship.FlushEvents()
            .OfType<Domain.Events.ApprenticeshipLearningChangedEvent>()
            .Should()
            .ContainSingle(e => e.LearningKey == apprenticeship.Key
                                 && e.AcademicYear == null
                                 && e.Operation == ApprenticeshipLearningOperation.Created);
    }
	

    [Test]
    public async Task ThenAnApprovedLearningCreatedEventIsRaised()
    {
        var (command, apprenticeship, learner) = SetUpNewLearner();

        await _commandHandler.Handle(command);

        var episode = apprenticeship.LatestEpisode;
        var price = episode.EpisodePrices.Single();

        apprenticeship.FlushEvents()
            .OfType<Domain.Events.ApprovedLearningCreatedEvent>()
            .Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new Domain.Events.ApprovedLearningCreatedEvent
            {
                LearnerKey = learner.Key,
                LearningKey = apprenticeship.Key,
                EpisodeKey = episode.Key,
                ApprovalsApprenticeshipId = command.ApprovalsApprenticeshipId,
                Uln = learner.Uln,
                DateOfBirth = learner.DateOfBirth,
                LearnerRef = string.Empty,
                Ukprn = command.UKPRN,
                TrainingCode = apprenticeship.TrainingCode,
                EmployerAccountId = command.EmployerAccountId,
                FundingAccountId = command.TransferSenderId!.Value,
                LegalEntityName = command.LegalEntityName,
                EmployerType = command.EmployerType,
                HasEHCP = learner.HasEHCP,
                IsCareLeaver = learner.IsCareLeaver,
                CareLeaverEmployerConsentGiven = learner.CareLeaverEmployerConsentGiven,
                Prices =
                [
                    new Types.LearningEpisodePrice
                    {
                        Key = price.Key,
                        StartDate = command.ActualStartDate!.Value,
                        EndDate = command.PlannedEndDate,
                        TrainingPrice = command.TrainingPrice,
                        EndPointAssessmentPrice = command.EndPointAssessmentPrice,
                        TotalPrice = command.TotalPrice
                    }
                ]
            });
    }

    [Test]
    public async Task AndThereIsNoTransferSender_ThenTheApprovedLearningCreatedEventIsFundedByTheEmployer()
    {
        var (command, apprenticeship, _) = SetUpNewLearner();
        command.TransferSenderId = null;

        await _commandHandler.Handle(command);

        apprenticeship.FlushEvents()
            .OfType<Domain.Events.ApprovedLearningCreatedEvent>()
            .Should().ContainSingle(e => e.FundingAccountId == command.EmployerAccountId);
    }

    [Test]
    public async Task AndTheLearnerAlreadyExists_ThenTheApprovedLearningCreatedEventHasTheStoredDateOfBirth()
    {
        var (command, apprenticeship, learner) = SetUpNewLearner();
        _learnerRepository.Setup(x => x.GetByUln(command.Uln)).ReturnsAsync(learner);

        await _commandHandler.Handle(command);

        learner.DateOfBirth.Should().NotBe(command.DateOfBirth);
        apprenticeship.FlushEvents()
            .OfType<Domain.Events.ApprovedLearningCreatedEvent>()
            .Should().ContainSingle(e => e.DateOfBirth == learner.DateOfBirth && e.LearnerKey == learner.Key);
    }

    [Test]
    public async Task WhenAnUnapprovedApprenticeshipAlreadyExistsThenNoApprovedLearningCreatedEventIsRaised()
    {
        var command = _fixture.Create<AddLearningCommand>();
        var apprenticeship = _fixture.Create<ApprenticeshipLearningDomainModel>();
        TestHelper.SetEpisode(apprenticeship, _fixture.CreateEpisodeDomainModel());

        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, command.LearningType, command.ApprovalsApprenticeshipId, It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(apprenticeship);

        await _commandHandler.Handle(command);

        apprenticeship.FlushEvents().OfType<Domain.Events.ApprovedLearningCreatedEvent>().Should().BeEmpty();
    }

    [TestCase(FundingPlatform.SLD, false, true)]
    [TestCase(FundingPlatform.SLD, true, false)]
    [TestCase(FundingPlatform.DAS, false, false)]
    public async Task AndTheApprenticeshipIsAlreadyApproved_ThenItIsNotCreatedOrApprovedAgain(FundingPlatform fundingPlatform, bool isRemoved, bool isRepublished)
    {
        var (command, _, learner) = SetUpNewLearner();
        var existing = CreateApproved(command, learner, x =>
        {
            x.FundingPlatform = fundingPlatform;
            x.IsRemoved = isRemoved;
        });
        SetUpAlreadyApproved(command, learner, existing);

        await _commandHandler.Handle(command);

        _learningService.Verify(x => x.AddLearning(It.IsAny<LearningDomainModel>()), Times.Never);
        _learningService.Verify(x => x.UpdateLearning(It.IsAny<LearningDomainModel>()), Times.Exactly(isRepublished ? 1 : 0));
        _learnerRepository.Verify(x => x.Add(It.IsAny<LearnerDomainModel>()), Times.Never);

        var events = existing.FlushEvents().ToList();
        events.Should().HaveCount(isRepublished ? 1 : 0);
        events.Should().BeEquivalentTo(isRepublished
            ? [Domain.Events.ApprovedLearningCreatedEvent.From(existing, existing.Episodes.Single(), learner)]
            : Array.Empty<object>(), options => options.RespectingRuntimeTypes());
    }

    [Test]
    public async Task AndTheApprenticeshipIsAlreadyApproved_ThenAnotherDraftForTheLearnerIsNotApproved()
    {
        var (command, draft, learner) = SetUpNewLearner();
        TestHelper.SetEpisode(draft, _fixture.CreateEpisodeDomainModel(x => x.IsApproved = false));
        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, command.LearningType, command.ApprovalsApprenticeshipId, It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(draft);
        SetUpAlreadyApproved(command, learner, CreateApproved(command, learner));

        await _commandHandler.Handle(command);

        draft.LatestEpisode.IsApproved.Should().BeFalse();
    }

    [Test]
    public async Task AndTheApprenticeshipIsAlreadyDuplicated_ThenTheSameOneIsAlwaysRepublished()
    {
        var (command, _, learner) = SetUpNewLearner();
        var first = CreateApproved(command, learner);
        var second = CreateApproved(command, learner);

        SetUpAlreadyApproved(command, learner, first, second);
        await _commandHandler.Handle(command);
        SetUpAlreadyApproved(command, learner, second, first);
        await _commandHandler.Handle(command);

        var republished = first.FlushEvents().Concat(second.FlushEvents())
            .OfType<Domain.Events.ApprovedLearningCreatedEvent>().ToList();
        republished.Should().HaveCount(2);
        republished.Select(x => x.LearningKey).Distinct().Should().ContainSingle();
    }

    [Test]
    public async Task WhenApprovingAShortCourse_ThenApprovedApprenticeshipsAreNotChecked()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .Create();

        await _commandHandler.Handle(command);

        _apprenticeshipLearningRepository.Verify(x => x.GetApproved(It.IsAny<string>(), It.IsAny<long>()), Times.Never);
    }

    private void SetUpAlreadyApproved(AddLearningCommand command, LearnerDomainModel learner, params ApprenticeshipLearningDomainModel[] existing)
    {
        _learnerRepository.Setup(x => x.GetByUln(command.Uln)).ReturnsAsync(learner);
        _apprenticeshipLearningRepository.Setup(x => x.GetApproved(command.Uln, command.ApprovalsApprenticeshipId)).ReturnsAsync(existing.ToList());
    }

    private ApprenticeshipLearningDomainModel CreateApproved(AddLearningCommand command, LearnerDomainModel learner, Action<ApprenticeshipEpisode>? configure = null)
    {
        var episode = _fixture.Create<ApprenticeshipEpisode>();
        episode.ApprovalsApprenticeshipId = command.ApprovalsApprenticeshipId;
        episode.IsApproved = true;
        episode.IsRemoved = false;
        episode.FundingPlatform = FundingPlatform.SLD;
        configure?.Invoke(episode);

        return ApprenticeshipLearningDomainModel.Get(new ApprenticeshipLearning
        {
            Key = Guid.NewGuid(),
            LearnerKey = learner.Key,
            TrainingCode = command.TrainingCode,
            Episodes = [episode]
        });
    }

    private (AddLearningCommand Command, ApprenticeshipLearningDomainModel Apprenticeship, LearnerDomainModel Learner) SetUpNewLearner()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.Apprenticeship)
            .Create();
        var apprenticeship = _fixture.Create<ApprenticeshipLearningDomainModel>();
        var learner = _fixture.Create<LearnerDomainModel>();

        _learnerFactory.Setup(x => x.CreateNew(command.Uln, command.DateOfBirth, command.FirstName, command.LastName, null)).Returns(learner);
        _apprenticeshipFactory.Setup(x => x.CreateNew(learner.Key, command.TrainingCode, command.TrainingCourseVersion, command.LearningType)).Returns(apprenticeship);

        return (command, apprenticeship, learner);
    }

    [Test]
    public async Task WhenAnUnapprovedShortCourseExistsThenItIsApproved()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .Create();

        var shortCourseLearning = _fixture.Create<ShortCourseLearningDomainModel>();

        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, LearningType.ApprenticeshipUnit, It.IsAny<long>(), It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(shortCourseLearning);

        command.UKPRN = shortCourseLearning.Episodes.First().Ukprn;
        await _commandHandler.Handle(command);

        shortCourseLearning.LatestEpisodeForProvider(command.UKPRN).IsApproved.Should().BeTrue();
        _learningService.Verify(x => x.UpdateLearning(shortCourseLearning));

        shortCourseLearning
            .FlushEvents()
            .OfType<Domain.Events.LearningApprovedEvent>()
            .Should()
            .ContainSingle(e => e.LearningKey == shortCourseLearning.Key
                                && e.EpisodeKey == shortCourseLearning.LatestEpisodeForProvider(command.UKPRN).Key
                                && e.ApprovalsApprenticeshipId == command.ApprovalsApprenticeshipId
                                && e.EmployerAccountId == command.EmployerAccountId
                                && e.FundingAccountId == (command.TransferSenderId ?? command.EmployerAccountId)
                                && e.LearnerKey == shortCourseLearning.LearnerKey
                                && e.LearnerRef == shortCourseLearning.LatestEpisodeForProvider(command.UKPRN).LearnerRef
                                && e.EmployerType == command.EmployerType);
    }

    [Test]
    public async Task WhenAnUnapprovedShortCourseExistsThenTheEmployerAccountIdIsUpdated()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .Create();

        var shortCourseLearning = _fixture.Create<ShortCourseLearningDomainModel>();

        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, LearningType.ApprenticeshipUnit, It.IsAny<long>(), It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(shortCourseLearning);

        command.UKPRN = shortCourseLearning.Episodes.First().Ukprn;
        await _commandHandler.Handle(command);

        shortCourseLearning.LatestEpisodeForProvider(command.UKPRN).EmployerAccountId.Should().Be(command.EmployerAccountId);
    }

    [Test]
    public async Task WhenAnUnapprovedShortCourseExistsThenTheEmployerTypeIsUpdated()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .Create();

        var shortCourseLearning = _fixture.Create<ShortCourseLearningDomainModel>();

        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, LearningType.ApprenticeshipUnit, It.IsAny<long>(), It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(shortCourseLearning);

        command.UKPRN = shortCourseLearning.Episodes.First().Ukprn;
        await _commandHandler.Handle(command);

        shortCourseLearning.LatestEpisodeForProvider(command.UKPRN).EmployerType.Should().Be(command.EmployerType);
    }

    [Test]
    public async Task WhenAnUnapprovedShortCourseExistsThenTheApprovalsApprenticeshipIdIsStored()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .Create();

        var shortCourseLearning = _fixture.Create<ShortCourseLearningDomainModel>();

        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, LearningType.ApprenticeshipUnit, It.IsAny<long>(), It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(shortCourseLearning);

        command.UKPRN = shortCourseLearning.Episodes.First().Ukprn;
        await _commandHandler.Handle(command);

        shortCourseLearning.LatestEpisodeForProvider(command.UKPRN).ApprovalsApprenticeshipId.Should().Be(command.ApprovalsApprenticeshipId);
    }

    [Test]
    public async Task WhenAnUnapprovedShortCourseExistsThenTheTransferSenderIdIsStored()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .Create();

        var shortCourseLearning = _fixture.Create<ShortCourseLearningDomainModel>();

        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, LearningType.ApprenticeshipUnit, It.IsAny<long>(), It.IsAny<string>(), It.IsAny<long>()))
            .ReturnsAsync(shortCourseLearning);

        command.UKPRN = shortCourseLearning.Episodes.First().Ukprn;
        await _commandHandler.Handle(command);

        shortCourseLearning.LatestEpisodeForProvider(command.UKPRN).TransferSenderId.Should().Be(command.TransferSenderId);
    }

    [Test]
    public async Task WhenAnUnapprovedShortCourseDoesNotExistThenDoNothing()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .Create();

        _learningService.Setup(x => x.GetUnapprovedLearning(command.Uln, LearningType.ApprenticeshipUnit, It.IsAny<long>(), It.IsAny<string>()))
            .ReturnsAsync(() => null);

        await _commandHandler.Handle(command);

        _learningService.Verify(x => x.UpdateLearning(It.IsAny<LearningDomainModel>()), Times.Never);
    }

    [Test]
    public async Task WhenApprovingShortCourseThenTrainingCodeIsPassedToGetUnapprovedLearning()
    {
        var command = _fixture.Build<AddLearningCommand>()
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .Create();

        var shortCourseLearning = _fixture.Create<ShortCourseLearningDomainModel>();
        command.UKPRN = shortCourseLearning.Episodes.First().Ukprn;

        _learningService
            .Setup(x => x.GetUnapprovedLearning(command.Uln, LearningType.ApprenticeshipUnit, It.IsAny<long>(), command.TrainingCode, It.IsAny<long>()))
            .ReturnsAsync(shortCourseLearning);

        await _commandHandler.Handle(command);

        _learningService.Verify(x => x.GetUnapprovedLearning(command.Uln, LearningType.ApprenticeshipUnit, It.IsAny<long>(), command.TrainingCode, It.IsAny<long>()), Times.Once);
    }
}
