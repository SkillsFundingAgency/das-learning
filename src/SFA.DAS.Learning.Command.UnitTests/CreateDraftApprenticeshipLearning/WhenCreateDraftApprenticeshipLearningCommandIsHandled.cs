using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using SFA.DAS.Learning.Command.CreateDraftApprenticeshipLearning;
using SFA.DAS.Learning.DataAccess.Entities.Learning;
using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Domain.Factories;
using SFA.DAS.Learning.Domain.Repositories;
using SFA.DAS.Learning.Enums;
using SFA.DAS.Learning.Infrastructure.Configuration;
using SFA.DAS.Learning.Models.UpdateModels;
using SFA.DAS.Learning.Models.UpdateModels.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SFA.DAS.Learning.Command.UnitTests.CreateDraftApprenticeshipLearning;

[TestFixture]
public class WhenCreateDraftApprenticeshipLearningCommandIsHandled
{
    private const long Ukprn = 12345678;
    private const string TrainingCode = "ST0001";
    private const int AcademicYear = 2526;
    private Fixture _fixture = null!;
    private Mock<ILearnerRepository> _learnerRepository = null!;
    private Mock<IApprenticeshipLearningRepository> _learningRepository = null!;
    private Mock<ILogger<CreateDraftApprenticeshipLearningCommandHandler>> _logger = null!;
    private ILearnerFactory _learnerFactory = null!;
    private ApprenticeshipOptInConfiguration _optInConfiguration = null!;

    private CreateDraftApprenticeshipLearningCommandHandler _handler = null!;

    [SetUp]
    public void Arrange()
    {
        _fixture = new Fixture();
        _learnerRepository = new Mock<ILearnerRepository>();
        _learningRepository = new Mock<IApprenticeshipLearningRepository>();
        _logger = new Mock<ILogger<CreateDraftApprenticeshipLearningCommandHandler>>();
        _learnerFactory = new LearnerFactory();
        _optInConfiguration = new ApprenticeshipOptInConfiguration
        {
            StartDate = new DateTime(2025, 8, 1),
            PaymentsOptedInProviders = [Ukprn]
        };

        _handler = new CreateDraftApprenticeshipLearningCommandHandler(
            _learnerFactory,
            _learnerRepository.Object,
            _learningRepository.Object,
            _optInConfiguration,
            _logger.Object);

        _learningRepository
            .Setup(x => x.GetOtherUnapprovedCourseLearnings(It.IsAny<Guid>(), It.IsAny<long>(), It.IsAny<string>()))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(It.IsAny<Guid>(), null, null))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());
    }

    [Test]
    public async Task Then_New_Learner_And_Learning_Are_Created_When_Learner_Does_Not_Exist()
    {
        // Arrange
        var command = CreateCommand();
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync((LearnerDomainModel?)null);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(It.IsAny<Guid>(), It.IsAny<long?>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Should().NotBeNull();
        _learnerRepository.Verify(x => x.Add(It.IsAny<LearnerDomainModel>()), Times.Once);
        _learningRepository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Once);
        _learningRepository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never);
        addedLearning.Should().NotBeNull();
        addedLearning!.LatestEpisode.IsApproved.Should().BeFalse();
        addedLearning.LatestEpisode.EmployerAccountId.Should().BeNull();
        addedLearning.LatestEpisode.EmployerType.Should().Be(EmployerType.Levy);
    }

    [Test]
    public async Task Then_LearnerRef_From_Command_Is_Persisted_On_The_New_Episode()
    {
        // Arrange
        const string learnerRef = "ABC123";
        var command = CreateCommand(learnerRef);
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync((LearnerDomainModel?)null);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(It.IsAny<Guid>(), It.IsAny<long?>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        // Act
        await _handler.Handle(command);

        // Assert
        addedLearning.Should().NotBeNull();
        addedLearning!.LatestEpisode.LearnerRef.Should().Be(learnerRef);
    }

    [Test]
    public async Task Then_A_Null_LearnerRef_On_The_Command_Does_Not_Throw_And_Results_In_An_Empty_String_On_The_Episode()
    {
        // Arrange
        var command = CreateCommand(learnerRef: null);
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync((LearnerDomainModel?)null);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(It.IsAny<Guid>(), It.IsAny<long?>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        // Act
        Func<Task> act = async () => await _handler.Handle(command);

        // Assert
        await act.Should().NotThrowAsync();
        addedLearning.Should().NotBeNull();
        addedLearning!.LatestEpisode.LearnerRef.Should().NotBeNull();
        addedLearning.LatestEpisode.LearnerRef.Should().Be(string.Empty);
    }

    [Test]
    public async Task Then_New_Learning_Is_Created_With_LearningType_From_Command()
    {
        // Arrange
        var command = CreateCommand();
        command.LearningUpdateContext.Delivery.LearningType = LearningType.FoundationApprenticeship;
        var learner = CreateLearner();
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        // Act
        await _handler.Handle(command);

        // Assert
        addedLearning.Should().NotBeNull();
        addedLearning!.LearningType.Should().Be(LearningType.FoundationApprenticeship);
    }

    [Test]
    public async Task Then_LearningType_Is_Updated_On_Existing_Unapproved_Learning()
    {
        // Arrange
        var command = CreateCommand();
        command.LearningUpdateContext.Delivery.LearningType = LearningType.FoundationApprenticeship;
        var learner = CreateLearner();
        var unapprovedLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedLearning });

        // Act
        await _handler.Handle(command);

        // Assert
        unapprovedLearning.LearningType.Should().Be(LearningType.FoundationApprenticeship);
    }

    [Test]
    public async Task Then_New_Learning_Is_Created_When_Learner_Exists_But_No_Learnings_Exist()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Should().NotBeNull();
        _learnerRepository.Verify(x => x.Add(It.IsAny<LearnerDomainModel>()), Times.Never);
        _learningRepository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Once);
        _learningRepository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never);
        addedLearning.Should().NotBeNull();
        addedLearning!.LatestEpisode.IsApproved.Should().BeFalse();
    }

    [Test]
    public async Task Then_NewApprenticeshipLearner_Change_Is_Returned_When_Learner_Does_Not_Exist()
    {
        // Arrange
        var command = CreateCommand();

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync((LearnerDomainModel?)null);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(It.IsAny<Guid>(), It.IsAny<long?>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.Changes.Should().Contain(LearningUpdateChanges.NewApprenticeshipLearner);
    }

    [Test]
    public async Task Then_NewApprenticeshipLearner_Change_Is_Returned_When_Learner_Exists_With_No_Apprenticeship_Learnings()
    {
        // Arrange - learner exists (for a short course), but has not apprenticeship
        var command = CreateCommand();
        var learner = CreateLearner();

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.Changes.Should().Contain(LearningUpdateChanges.NewApprenticeshipLearner);
    }

    [Test]
    public async Task Then_NewApprenticeshipLearner_Change_Is_Not_Returned_When_Learner_Has_A_Apprenticeship_Learning_History()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var historicLearning = CreateLearning(isApproved: true);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { historicLearning });

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.Changes.Should().NotContain(LearningUpdateChanges.NewApprenticeshipLearner);
    }

    [Test]
    public async Task Then_NewApprenticeshipLearner_Change_Is_Returned_When_Learner_Only_Has_A_Removed_Historic_Learning()
    {
        // Arrange - the historic learning was approved, but it's since been removed, so it doesn't count as real history
        var command = CreateCommand();
        var learner = CreateLearner();
        var removedHistoricLearning = CreateLearning(isApproved: true, isRemoved: true);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { removedHistoricLearning });

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.Changes.Should().Contain(LearningUpdateChanges.NewApprenticeshipLearner);
    }

    [Test]
    public async Task Then_NewApprenticeshipLearner_Change_Is_Returned_When_Learner_Only_Has_An_Unapproved_Historic_Learning()
    {
        // Arrange - an old, never-approved draft under a different course doesn't count as real history
        var command = CreateCommand();
        var learner = CreateLearner();
        var unapprovedHistoricLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedHistoricLearning });

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.Changes.Should().Contain(LearningUpdateChanges.NewApprenticeshipLearner);
    }

    [Test]
    public async Task Then_NewApprenticeshipLearner_Change_Is_Not_Returned_When_Any_Episode_Of_A_Historic_Learning_Is_Approved_And_Not_Removed()
    {
        // Arrange - a learning that moved between providers: an old removed episode plus a current approved, non-removed one.
        // Even though it's not the *latest* episode that matters here, one approved-and-not-removed episode anywhere is enough to count as real history
        var command = CreateCommand();
        var learner = CreateLearner();
        var historicLearningWithMultipleEpisodes = CreateLearningWithEpisodes(
            CreateEpisode(isApproved: true, isRemoved: true, startDate: new DateTime(2019, 8, 1), endDate: new DateTime(2020, 7, 31)),
            CreateEpisode(isApproved: true, isRemoved: false, startDate: new DateTime(2025, 8, 1), endDate: new DateTime(2026, 7, 31)));

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { historicLearningWithMultipleEpisodes });

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.Changes.Should().NotContain(LearningUpdateChanges.NewApprenticeshipLearner);
    }

    [Test]
    public async Task Then_New_Learning_Is_Created_When_All_Existing_Learnings_Are_Approved()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var approvedLearning = CreateLearning(isApproved: true);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { approvedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Should().NotBeNull();
        _learningRepository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Once);
        _learningRepository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never);
    }

    [Test]
    public async Task Then_Existing_Learning_Is_Reinstated_When_A_Single_Removed_And_Approved_Learning_Exists()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var removedLearning = CreateLearning(isApproved: true, isRemoved: true);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { removedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Should().NotBeNull();
        _learningRepository.Verify(x => x.Update(removedLearning), Times.Once);
        _learningRepository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never);
        removedLearning.LatestEpisode.IsRemoved.Should().BeFalse();
        removedLearning.LatestEpisode.IsApproved.Should().BeTrue();
        result!.Changes.Should().Contain(LearningUpdateChanges.Reinstated);
    }

    [Test]
    public async Task Then_A_Reinstatement_With_A_Start_Date_Change_Returns_A_Change_Requiring_Approval()
    {
        // Arrange
        var command = CreateCommand(); // costs start 2025-08-01
        var learner = CreateLearner();
        var removedEpisode = CreateEpisode(isApproved: true, isRemoved: true, startDate: new DateTime(2025, 9, 1));
        removedEpisode.FundingPlatform = FundingPlatform.DAS;
        var removedLearning = CreateLearningWithEpisodes(removedEpisode);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { removedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        var startDateChange = result!.ChangeDetails.Should().ContainSingle(x => x.ChangeType == LearningUpdateChanges.StartDate).Subject;
        startDateChange.RequiresApproval.Should().BeTrue();
        startDateChange.Old!.GetValue<string>().Should().Be("2025-09-01");
        startDateChange.New!.GetValue<string>().Should().Be("2025-08-01");
        result.FurtherApprovalNeeded.Should().BeTrue();
    }

    [Test]
    public async Task Then_A_Reinstatement_Returns_The_Episode_Details_Needed_To_Ask_Approvals()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var removedLearning = CreateLearning(isApproved: true, isRemoved: true, startDate: new DateTime(2025, 9, 1));

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { removedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.ApprovalsApprenticeshipId.Should().Be(removedLearning.LatestEpisode.ApprovalsApprenticeshipId);
        result.LearningType.Should().Be(removedLearning.LearningType);
        result.IsApproved.Should().BeTrue();
    }

    [Test]
    public async Task Then_A_Draft_Upsert_With_A_Start_Date_Change_Does_Not_Require_Approval()
    {
        // Arrange
        var command = CreateCommand(); // costs start 2025-08-01
        var learner = CreateLearner();
        var unapprovedLearning = CreateLearning(isApproved: false, startDate: new DateTime(2025, 9, 1));

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.ChangeDetails.Should().Contain(x => x.ChangeType == LearningUpdateChanges.StartDate);
        result.ChangeDetails.Should().NotContain(x => x.RequiresApproval);
        result.FurtherApprovalNeeded.Should().BeFalse();
        result.IsApproved.Should().BeFalse();
    }

    [Test]
    public async Task Then_A_New_Draft_Does_Not_Require_Approval()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.ChangeDetails.Should().NotContain(x => x.RequiresApproval);
        result.FurtherApprovalNeeded.Should().BeFalse();
        result.IsApproved.Should().BeFalse();
    }

    [Test]
    public async Task Then_Result_Contains_The_LearnerKey_When_An_Existing_Learning_Is_Updated()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var removedLearning = CreateLearning(isApproved: true, isRemoved: true);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { removedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result!.LearnerKey.Should().Be(learner.Key);
    }

    [Test]
    public async Task Then_Result_Contains_The_LearnerKey_When_A_New_Learning_Is_Created()
    {
        // Arrange
        var command = CreateCommand();
        LearnerDomainModel? addedLearner = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync((LearnerDomainModel?)null);

        _learnerRepository
            .Setup(x => x.Add(It.IsAny<LearnerDomainModel>()))
            .Callback<LearnerDomainModel>(l => addedLearner = l)
            .Returns(Task.CompletedTask);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(It.IsAny<Guid>(), It.IsAny<long?>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        addedLearner.Should().NotBeNull();
        result!.LearnerKey.Should().Be(addedLearner!.Key);
    }

    [Test]
    public async Task Then_New_Learning_Is_Created_When_Multiple_Removed_And_Approved_Learnings_Exist()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var firstRemovedLearning = CreateLearning(isApproved: true, isRemoved: true);
        var secondRemovedLearning = CreateLearning(isApproved: true, isRemoved: true);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { firstRemovedLearning, secondRemovedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Should().NotBeNull();
        _learningRepository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Once);
        _learningRepository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never);
    }

    [Test]
    public async Task Then_A_Learning_Changed_Event_Is_Raised_With_Created_Operation_For_A_New_Learning()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        // Act
        await _handler.Handle(command);

        // Assert
        addedLearning.Should().NotBeNull();
        addedLearning!.FlushEvents()
            .OfType<Domain.Events.ApprenticeshipLearningChangedEvent>()
            .Should()
            .ContainSingle(e => e.LearningKey == addedLearning.Key
                                 && e.AcademicYear == AcademicYear
                                 && e.Operation == ApprenticeshipLearningOperation.Created);
    }

    [Test]
    public async Task Then_A_Draft_Created_With_A_WithdrawalDate_Is_Withdrawn_But_No_Withdrawn_Event_Is_Raised()
    {
        // Arrange - creating a draft is not a change: the episode is created already withdrawn, and Approvals
        // (which has no ApprovalsApprenticeshipId for a draft) must not be sent a LearningWithdrawnEvent
        var withdrawalDate = new DateTime(2025, 10, 1);
        var command = CreateCommand();
        command.LearningUpdateContext.OnProgrammeDetails.WithdrawalDate = withdrawalDate;
        var learner = CreateLearner();
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.Handle(command);

        // Assert
        addedLearning.Should().NotBeNull();
        addedLearning!.LatestEpisode.WithdrawalDate.Should().Be(withdrawalDate);
        addedLearning.FlushEvents().OfType<Domain.Events.LearningWithdrawnEvent>().Should().BeEmpty();
        result!.Changes.Should().NotContain(LearningUpdateChanges.Withdrawal);
    }

    [Test]
    public async Task Then_A_WithdrawalDate_Added_To_An_Existing_Draft_Is_Stored_But_No_Withdrawn_Event_Is_Raised()
    {
        // Arrange - repeat POST of an unapproved draft: Approvals has no record of it yet (ApprovalsApprenticeshipId would be 0)
        var withdrawalDate = new DateTime(2025, 10, 1);
        var command = CreateCommand();
        command.LearningUpdateContext.OnProgrammeDetails.WithdrawalDate = withdrawalDate;
        var learner = CreateLearner();
        var unapprovedLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        unapprovedLearning.LatestEpisode.WithdrawalDate.Should().Be(withdrawalDate);
        unapprovedLearning.FlushEvents().OfType<Domain.Events.LearningWithdrawnEvent>().Should().BeEmpty();
        result!.Changes.Should().Contain(LearningUpdateChanges.Withdrawal);
    }

    [Test]
    public async Task Then_A_Learning_Changed_Event_Is_Raised_With_Removed_Operation_For_The_Omitted_Course()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var missingLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.GetOtherUnapprovedCourseLearnings(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { missingLearning });

        // Act
        await _handler.Handle(command);

        // Assert
        missingLearning.FlushEvents()
            .OfType<Domain.Events.ApprenticeshipLearningChangedEvent>()
            .Should()
            .ContainSingle(e => e.LearningKey == missingLearning.Key
                                 && e.AcademicYear == AcademicYear
                                 && e.Operation == ApprenticeshipLearningOperation.Removed);
    }

    [Test]
    public async Task Then_No_Learning_Removed_Event_Is_Raised_For_The_Omitted_Unapproved_Course()
    {
        // Arrange - the omitted course is an unapproved draft: Approvals has no record of it, so is not told it was removed
        var command = CreateCommand();
        var learner = CreateLearner();
        var missingLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.GetOtherUnapprovedCourseLearnings(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { missingLearning });

        // Act
        await _handler.Handle(command);

        // Assert
        missingLearning.LatestEpisode.IsRemoved.Should().BeTrue();
        missingLearning.FlushEvents().OfType<Domain.Events.LearningRemovedEvent>().Should().BeEmpty();
    }

    [Test]
    public async Task Then_Existing_Unapproved_Learning_Is_Updated_When_A_Single_Unapproved_Learning_Exists()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var unapprovedLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Should().NotBeNull();
        _learnerRepository.Verify(x => x.Update(learner), Times.Once);
        _learningRepository.Verify(x => x.Update(unapprovedLearning), Times.Once);
        _learningRepository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()), Times.Never);
        unapprovedLearning.LatestEpisode.IsApproved.Should().BeFalse();
    }

    [Test]
    public async Task Then_Result_Reflects_Updated_Learning_When_Unapproved_Learning_Exists()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var unapprovedLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Should().NotBeNull();
        result!.LearningKey.Should().Be(unapprovedLearning.Key);
        result.LearningEpisodeKey.Should().Be(unapprovedLearning.LatestEpisode.Key);
    }

    [Test]
    public async Task Then_A_Learning_Changed_Event_Is_Raised_With_Updated_Operation_When_An_Existing_Draft_Changes()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var unapprovedLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedLearning });

        // Act
        await _handler.Handle(command);

        // Assert
        var raisedEvent = unapprovedLearning.FlushEvents().OfType<Domain.Events.ApprenticeshipLearningChangedEvent>().SingleOrDefault();
        raisedEvent.Should().NotBeNull();
        raisedEvent!.LearningKey.Should().Be(unapprovedLearning.Key);
        raisedEvent.AcademicYear.Should().Be(AcademicYear);
        raisedEvent.Operation.Should().Be(ApprenticeshipLearningOperation.Updated);
        raisedEvent.Changes.Should().NotBeEmpty();
    }

    [Test]
    public async Task Then_A_Learning_Changed_Event_Is_Not_Raised_When_The_Repeat_Draft_Post_Is_A_No_Op()
    {
        // Arrange - re-POSTing a draft with a payload identical to the stored learning/learner must not raise
        // a history event, since Update() detects no field-level changes.
        var command = CreateCommand();
        var learner = CreateLearner();
        var unapprovedLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedLearning });

        // Pre-sync the domain models to the command's data so the real Update() call detects no changes
        _ = unapprovedLearning.Update(command.LearningUpdateContext);
        _ = learner.Update(command.LearningUpdateContext);

        // Act
        await _handler.Handle(command);

        // Assert
        unapprovedLearning.FlushEvents().OfType<Domain.Events.ApprenticeshipLearningChangedEvent>().Should().BeEmpty();
    }

    [Test]
    public async Task Then_PersonalDetailsChangedEvent_Is_Added_When_Personal_Details_Have_Changed()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var unapprovedLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { unapprovedLearning });

        // Act
        await _handler.Handle(command);

        // Assert
        AssertPersonalDetailsEvent(learner, unapprovedLearning.LatestEpisode.ApprovalsApprenticeshipId, unapprovedLearning.Key, command.LearningUpdateContext.Learner.FirstName, command.LearningUpdateContext.Learner.LastName);
    }

    [Test]
    public async Task Then_GetAllByLearnerKey_Is_Called_With_Ukprn_And_TrainingCode_Filters()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        await _handler.Handle(command);

        // Assert
        _learningRepository.Verify(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode), Times.Once);
    }

    [Test]
    public async Task Then_Exception_Is_Thrown_When_Multiple_Unapproved_Learnings_Exist()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var firstUnapprovedLearning = CreateLearning(isApproved: false);
        var secondUnapprovedLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { firstUnapprovedLearning, secondUnapprovedLearning });

        // Act
        Func<Task> act = () => _handler.Handle(command);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Test]
    public async Task Then_The_Other_Unapproved_Course_Is_Marked_Removed_When_Exactly_One_Exists()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var missingLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.GetOtherUnapprovedCourseLearnings(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { missingLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        missingLearning.LatestEpisode.IsRemoved.Should().BeTrue();
        _learningRepository.Verify(x => x.Update(missingLearning), Times.Once);
        result!.RemovedLearningKey.Should().Be(missingLearning.Key);
    }

    [Test]
    public async Task Then_Other_Unapproved_Courses_Are_Left_Alone_When_More_Than_One_Exists()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();
        var firstOtherLearning = CreateLearning(isApproved: false);
        var secondOtherLearning = CreateLearning(isApproved: false);

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.GetOtherUnapprovedCourseLearnings(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { firstOtherLearning, secondOtherLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        firstOtherLearning.LatestEpisode.IsRemoved.Should().BeFalse();
        secondOtherLearning.LatestEpisode.IsRemoved.Should().BeFalse();
        _learningRepository.Verify(x => x.Update(firstOtherLearning), Times.Never);
        _learningRepository.Verify(x => x.Update(secondOtherLearning), Times.Never);
        result!.RemovedLearningKey.Should().BeNull();
    }

    [Test]
    public async Task Then_An_Other_Unapproved_Course_From_A_Different_Academic_Year_Is_Left_Alone()
    {
        // Arrange - candidate is an unapproved draft from AY 24/25, already completed before AY 25/26 starts,
        // so it doesn't overlap the AY the incoming POST is submitted for and must not be treated as "switched away from"
        var command = CreateCommand();
        var learner = CreateLearner();
        var priorYearLearning = CreateLearning(isApproved: false,
            startDate: new DateTime(2024, 8, 1),
            endDate: new DateTime(2025, 7, 31),
            completionDate: new DateTime(2025, 6, 1));

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.GetOtherUnapprovedCourseLearnings(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { priorYearLearning });

        // Act
        var result = await _handler.Handle(command);

        // Assert
        priorYearLearning.LatestEpisode.IsRemoved.Should().BeFalse();
        _learningRepository.Verify(x => x.Update(priorYearLearning), Times.Never);
        result!.RemovedLearningKey.Should().BeNull();
    }

    [Test]
    public async Task Then_Nothing_Happens_When_No_Other_Unapproved_Courses_Exist()
    {
        // Arrange
        var command = CreateCommand();
        var learner = CreateLearner();

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Should().NotBeNull();
        result!.RemovedLearningKey.Should().BeNull();
    }

    [Test]
    public async Task Then_A_New_Learner_At_A_Payments_Opted_In_Provider_Starting_On_The_Opt_In_Date_Is_Funded_By_DAS()
    {
        var command = CreateCommand();
        var addedLearning = SetUpNewLearnerWithNoLearnings();

        await _handler.Handle(command);

        addedLearning().LatestEpisode.FundingPlatform.Should().Be(FundingPlatform.DAS);
    }

    [Test]
    public async Task Then_A_New_Learner_At_A_Provider_Not_Opted_Into_Payments_Is_Funded_By_SLD()
    {
        _optInConfiguration.PaymentsOptedInProviders = [Ukprn + 1];
        var command = CreateCommand();
        var addedLearning = SetUpNewLearnerWithNoLearnings();

        await _handler.Handle(command);

        addedLearning().LatestEpisode.FundingPlatform.Should().Be(FundingPlatform.SLD);
    }

    [Test]
    public async Task Then_A_New_Learner_Starting_Before_The_Opt_In_Date_Is_Funded_By_SLD()
    {
        _optInConfiguration.StartDate = new DateTime(2025, 8, 2);
        var command = CreateCommand();
        var addedLearning = SetUpNewLearnerWithNoLearnings();

        await _handler.Handle(command);

        addedLearning().LatestEpisode.FundingPlatform.Should().Be(FundingPlatform.SLD);
    }

    [Test]
    public async Task Then_A_Learner_With_An_Approved_Learning_Elsewhere_Is_Funded_By_SLD()
    {
        var command = CreateCommand();
        var learner = CreateLearner();
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel> { CreateLearning(isApproved: true) });

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        await _handler.Handle(command);

        addedLearning!.LatestEpisode.FundingPlatform.Should().Be(FundingPlatform.SLD);
    }

    [TestCase("2025-07-31", FundingPlatform.SLD, "2025-08-01", FundingPlatform.DAS)]
    [TestCase("2025-08-01", FundingPlatform.DAS, "2025-07-31", FundingPlatform.SLD)]
    public async Task Then_An_Existing_Drafts_Funding_Platform_Follows_Its_Corrected_Start_Date(
        DateTime originalStartDate, FundingPlatform originalFundingPlatform, DateTime correctedStartDate, FundingPlatform expectedFundingPlatform)
    {
        var command = CreateCommand();
        command.LearningUpdateContext.OnProgrammeDetails.Costs.Single().FromDate = correctedStartDate;
        var existingDraft = CreateLearningWithFundingPlatform(originalFundingPlatform, isApproved: false, startDate: originalStartDate);
        SetUpExistingLearning(command, existingDraft);

        await _handler.Handle(command);

        existingDraft.LatestEpisode.FundingPlatform.Should().Be(expectedFundingPlatform);
    }

    [TestCase(true, FundingPlatform.SLD, FundingPlatform.DAS)]
    [TestCase(false, FundingPlatform.DAS, FundingPlatform.SLD)]
    public async Task Then_An_Existing_Drafts_Funding_Platform_Follows_Its_Providers_Payments_Opt_In(
        bool isOptedIn, FundingPlatform originalFundingPlatform, FundingPlatform expectedFundingPlatform)
    {
        _optInConfiguration.PaymentsOptedInProviders = isOptedIn ? [Ukprn] : [];
        var command = CreateCommand();
        var existingDraft = CreateLearningWithFundingPlatform(originalFundingPlatform, isApproved: false);
        SetUpExistingLearning(command, existingDraft);

        await _handler.Handle(command);

        existingDraft.LatestEpisode.FundingPlatform.Should().Be(expectedFundingPlatform);
    }

    [TestCase(true, FundingPlatform.SLD, FundingPlatform.DAS)]
    [TestCase(false, FundingPlatform.DAS, FundingPlatform.SLD)]
    public async Task Then_An_Existing_Drafts_Funding_Platform_Follows_Whether_The_Learner_Is_New(
        bool isNewLearner, FundingPlatform originalFundingPlatform, FundingPlatform expectedFundingPlatform)
    {
        var command = CreateCommand();
        var existingDraft = CreateLearningWithFundingPlatform(originalFundingPlatform, isApproved: false);
        var otherLearning = CreateLearning(isApproved: true, isRemoved: isNewLearner);
        SetUpExistingLearning(command, existingDraft, otherLearning);

        await _handler.Handle(command);

        existingDraft.LatestEpisode.FundingPlatform.Should().Be(expectedFundingPlatform);
    }

    [Test]
    public async Task Then_A_Removed_Drafts_Funding_Platform_Is_Updated_When_It_Is_Reinstated()
    {
        var command = CreateCommand();
        var removedDraft = CreateLearningWithFundingPlatform(FundingPlatform.SLD, isApproved: false, isRemoved: true);
        SetUpExistingLearning(command, removedDraft);

        await _handler.Handle(command);

        removedDraft.LatestEpisode.IsRemoved.Should().BeFalse();
        removedDraft.LatestEpisode.FundingPlatform.Should().Be(FundingPlatform.DAS);
    }

    [TestCase(true, FundingPlatform.SLD)]
    [TestCase(false, FundingPlatform.DAS)]
    public async Task Then_A_Reinstated_Approved_Learning_Keeps_Its_Funding_Platform(bool isOptedIn, FundingPlatform fundingPlatform)
    {
        _optInConfiguration.PaymentsOptedInProviders = isOptedIn ? [Ukprn] : [];
        var command = CreateCommand();
        var removedLearning = CreateLearningWithFundingPlatform(fundingPlatform, isApproved: true, isRemoved: true);
        SetUpExistingLearning(command, removedLearning);

        await _handler.Handle(command);

        removedLearning.LatestEpisode.IsRemoved.Should().BeFalse();
        removedLearning.LatestEpisode.FundingPlatform.Should().Be(fundingPlatform);
    }

    [Test]
    public async Task Then_The_Change_Event_For_An_Existing_Draft_Has_Its_Updated_Funding_Platform()
    {
        var command = CreateCommand();
        var existingDraft = CreateLearningWithFundingPlatform(FundingPlatform.SLD, isApproved: false, startDate: new DateTime(2025, 7, 31));
        SetUpExistingLearning(command, existingDraft);

        await _handler.Handle(command);

        var changedEvent = existingDraft.FlushEvents().OfType<Domain.Events.ApprenticeshipLearningChangedEvent>().Single();
        changedEvent.Snapshot.Episodes.Single().FundingPlatform.Should().Be(FundingPlatform.DAS);
    }

    private ApprenticeshipLearningDomainModel CreateLearningWithFundingPlatform(FundingPlatform fundingPlatform, bool isApproved, bool isRemoved = false, DateTime? startDate = null)
    {
        var episode = CreateEpisode(isApproved, isRemoved, startDate);
        episode.FundingPlatform = fundingPlatform;
        return CreateLearningWithEpisodes(episode);
    }

    private void SetUpExistingLearning(CreateDraftApprenticeshipLearningCommand command, ApprenticeshipLearningDomainModel existingLearning, params ApprenticeshipLearningDomainModel[] otherLearnings)
    {
        var learner = CreateLearner();

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync(learner);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, null, null))
            .ReturnsAsync([existingLearning, .. otherLearnings]);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(learner.Key, command.Ukprn, command.TrainingCode))
            .ReturnsAsync([existingLearning]);
    }

    [Test]
    public async Task Then_The_Result_Says_A_New_Learner_At_A_Payments_Opted_In_Provider_Is_Paid_By_DAS()
    {
        var command = CreateCommand();
        SetUpNewLearnerWithNoLearnings();

        var result = await _handler.Handle(command);

        result!.IsPaidByDas.Should().BeTrue();
    }

    [Test]
    public async Task Then_The_Result_Says_A_New_Learner_At_A_Provider_Not_Opted_Into_Payments_Is_Not_Paid_By_DAS()
    {
        _optInConfiguration.PaymentsOptedInProviders = [Ukprn + 1];
        var command = CreateCommand();
        SetUpNewLearnerWithNoLearnings();

        var result = await _handler.Handle(command);

        result!.IsPaidByDas.Should().BeFalse();
    }

    [Test]
    public async Task Then_The_Result_Says_A_New_Learner_Starting_Before_The_Opt_In_Date_Is_Not_Paid_By_DAS()
    {
        _optInConfiguration.StartDate = new DateTime(2025, 8, 2);
        var command = CreateCommand();
        SetUpNewLearnerWithNoLearnings();

        var result = await _handler.Handle(command);

        result!.IsPaidByDas.Should().BeFalse();
    }

    [TestCase(FundingPlatform.SLD, true)]
    [TestCase(FundingPlatform.DAS, false)]
    public async Task Then_The_Result_Reflects_The_Updated_Funding_Platform_Of_An_Existing_Draft(FundingPlatform originalFundingPlatform, bool isOptedIn)
    {
        _optInConfiguration.PaymentsOptedInProviders = isOptedIn ? [Ukprn] : [];
        var command = CreateCommand();
        var existingDraft = CreateLearningWithFundingPlatform(originalFundingPlatform, isApproved: false);
        SetUpExistingLearning(command, existingDraft);

        var result = await _handler.Handle(command);

        result!.IsPaidByDas.Should().Be(isOptedIn);
    }

    private Func<ApprenticeshipLearningDomainModel> SetUpNewLearnerWithNoLearnings()
    {
        ApprenticeshipLearningDomainModel? addedLearning = null;

        _learnerRepository
            .Setup(x => x.GetByUln(It.IsAny<string>()))
            .ReturnsAsync((LearnerDomainModel?)null);

        _learningRepository
            .Setup(x => x.GetAllByLearnerKey(It.IsAny<Guid>(), It.IsAny<long?>(), It.IsAny<string?>()))
            .ReturnsAsync(new List<ApprenticeshipLearningDomainModel>());

        _learningRepository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearningDomainModel>()))
            .Callback<ApprenticeshipLearningDomainModel>(l => addedLearning = l)
            .Returns(Task.CompletedTask);

        return () => addedLearning!;
    }

    private void AssertPersonalDetailsEvent(
        LearnerDomainModel domainModel,
        long approvalsApprenticeshipId,
        Guid learningKey,
        string firstName,
        string lastName)
    {
        var domainEvent = domainModel.FlushEvents().OfType<Domain.Events.PersonalDetailsChangedEvent>().SingleOrDefault();

        domainEvent.Should().NotBeNull();

        domainEvent!.ApprovalsApprenticeshipId.Should().Be(approvalsApprenticeshipId);
        domainEvent.LearningKey.Should().Be(learningKey);
        domainEvent.FirstName.Should().Be(firstName);
        domainEvent.LastName.Should().Be(lastName);

    }

    private CreateDraftApprenticeshipLearningCommand CreateCommand(string? learnerRef = null)
    {
        var firstName = "UpdatedFirstName";
        var lastName = "UpdatedLastName";
        var dateOfBirth = new DateTime(2000, 1, 1);

        var model = new LearningUpdateContext
        {
            ApprovalsApprenticeshipId = _fixture.Create<long>(),
            LearnerRef = learnerRef ?? string.Empty,
            Learner = new LearnerModel
            {
                Uln = "1234567890",
                FirstName = firstName,
                LastName = lastName,
                DateOfBirth = dateOfBirth,
                EmailAddress = "test@example.com"
            },
            Care = new CareDetails
            {
                HasEHCP = true,
                IsCareLeaver = true,
                CareLeaverEmployerConsentGiven = true
            },
            Delivery = new DeliveryDetails(),
            Learning = new LearningUpdateDetails
            {
                CompletionDate = null
            },
            EnglishAndMathsCourses =
            [
                new EnglishAndMathsUpdateDetails
                {
                    Course = "ST0001",
                    LearnAimRef = "ENG001",
                    StartDate = new DateTime(2025, 8, 1),
                    PlannedEndDate = new DateTime(2026, 7, 31),
                    Amount = 100,
                    BreaksInLearning = [],
                    LearningSupport = []
                }
            ],
            OnProgrammeDetails = new OnProgrammeDetails
            {
                ExpectedEndDate = new DateTime(2026, 7, 31),
                AchievementDate = null,
                PauseDate = null,
                BreaksInLearning = [],
                WithdrawalDate = null,
                LearningSupport =
                [
                    new LearningSupportDetails
                    {
                        StartDate = new DateTime(2025, 8, 1),
                        EndDate = new DateTime(2026, 7, 31)
                    }
                ],
                Costs =
                [
                    new Cost
                    {
                        FromDate = new DateTime(2025, 8, 1),
                        TrainingPrice = 1000,
                        EpaoPrice = 200
                    }
                ]
            }
        };

        return new CreateDraftApprenticeshipLearningCommand(Ukprn, model, TrainingCode, AcademicYear);
    }

    private LearnerDomainModel CreateLearner()
    {
        var entity = _fixture.Build<Learner>()
            .With(x => x.Uln, "1234567890")
            .With(x => x.FirstName, "OriginalFirstName")
            .With(x => x.LastName, "OriginalLastName")
            .With(x => x.DateOfBirth, new DateTime(1999, 1, 1))
            .Create();

        return LearnerDomainModel.Get(entity);
    }

    private ApprenticeshipLearningDomainModel CreateLearning(bool isApproved, bool isRemoved = false, DateTime? startDate = null, DateTime? endDate = null, DateTime? completionDate = null, DateTime? withdrawalDate = null)
    {
        return CreateLearningWithEpisodes(CreateEpisode(isApproved, isRemoved, startDate, endDate, completionDate, withdrawalDate));
    }

    private ApprenticeshipEpisode CreateEpisode(bool isApproved, bool isRemoved = false, DateTime? startDate = null, DateTime? endDate = null, DateTime? completionDate = null, DateTime? withdrawalDate = null)
    {
        var episode = new ApprenticeshipEpisode
        {
            Key = Guid.NewGuid(),
            LearningKey = Guid.NewGuid(),
            ApprovalsApprenticeshipId = _fixture.Create<long>(),
            Ukprn = Ukprn,
            EmployerAccountId = 100,
            EmployerType = EmployerType.Levy,
            LegalEntityName = "Test",
            TrainingCode = TrainingCode,
            IsApproved = isApproved,
            IsRemoved = isRemoved,
            CompletionDate = completionDate,
            WithdrawalDate = withdrawalDate,
            LearningSupport = new List<ApprenticeshipLearningSupport>(),
            BreaksInLearning = new List<EpisodeBreakInLearning>()
        };

        episode.Prices = new List<EpisodePrice>
        {
            new EpisodePrice
            {
                Key = Guid.NewGuid(),
                EpisodeKey = episode.Key,
                StartDate = startDate ?? new DateTime(2025, 8, 1),
                EndDate = endDate ?? new DateTime(2026, 7, 31),
                TrainingPrice = 1000,
                EndPointAssessmentPrice = 200,
                TotalPrice = 1200
            }
        };

        return episode;
    }

    private ApprenticeshipLearningDomainModel CreateLearningWithEpisodes(params ApprenticeshipEpisode[] episodes)
    {
        var entity = new ApprenticeshipLearning
        {
            Key = Guid.NewGuid(),
            LearnerKey = Guid.NewGuid(),
            Episodes = episodes.ToList(),
            EnglishAndMathsCourses = new List<EnglishAndMaths>()
        };

        foreach (var episode in episodes)
        {
            episode.LearningKey = entity.Key;
        }

        return ApprenticeshipLearningDomainModel.Get(entity);
    }
}
