using AutoFixture;
using Dapper.Contrib.Extensions;
using Microsoft.Data.SqlClient;
using SFA.DAS.Learning.AcceptanceTests.Helpers;
using SFA.DAS.Learning.Command.CreateDraftApprenticeshipLearning;
using SFA.DAS.Learning.DataAccess.Entities.Learning;
using SFA.DAS.Learning.InnerApi.Requests.Apprenticeships;
using SFA.DAS.CommitmentsV2.Messages.Events;

namespace SFA.DAS.Learning.AcceptanceTests.StepDefinitions;

[Binding]
public class ApprovalCreatedStepDefinitions
{
    private readonly ScenarioContext _scenarioContext;
    private readonly TestContext _testContext;
    private readonly Fixture _fixture;
    private readonly LearningDataSeeder _learningDataSeeder;

    public ApprovalCreatedStepDefinitions(ScenarioContext scenarioContext, TestContext testContext)
    {
        _scenarioContext = scenarioContext;
        _testContext = testContext;
        _fixture = new Fixture();
        _learningDataSeeder = new LearningDataSeeder(_scenarioContext, _testContext, _fixture);
    }

    [Given(@"No apprenticeship exists")]
    public void GivenNoApprenticeshipExists()
    {
        GivenNoApprenticeshipExistsForLearnerWithUln(_fixture.Create<long>().ToString());
    }

    [Given(@"No apprenticeship exists for a learner with the payments opted-in provider")]
    public void GivenNoApprenticeshipExistsAtThePaymentsOptedInProvider()
    {
        GivenNoApprenticeshipExists();
        var approvalCreatedEvent = _scenarioContext.GetApprenticeshipCreatedEvent();
        approvalCreatedEvent.ProviderId = Constants.UkPrn;
        approvalCreatedEvent.ActualStartDate = approvalCreatedEvent.PriceEpisodes.Single().FromDate;
        approvalCreatedEvent.StartDate = approvalCreatedEvent.PriceEpisodes.Single().FromDate;
        approvalCreatedEvent.EndDate = approvalCreatedEvent.PriceEpisodes.Single().ToDate!.Value;
    }

    [Given(@"No apprenticeship exists for learner with Uln (.*)")]
    public void GivenNoApprenticeshipExistsForLearnerWithUln(string uln)
    {
        var approvalCreatedEvent = _fixture.Build<CommitmentsV2.Messages.Events.ApprenticeshipCreatedEvent>()
            .With(_ => _.TrainingCourseVersion, "1.0")
            .With(_ => _.IsOnFlexiPaymentPilot, true)
            .With(_ => _.Uln, uln)
            .With(_ => _.TrainingCode, _fixture.Create<int>().ToString)
            .With(_ => _.PriceEpisodes, new CommitmentsV2.Messages.Events.PriceEpisode[] {
                new CommitmentsV2.Messages.Events.PriceEpisode
                {
                    Cost = 6500,
                    FromDate = TokenisableDateTime.FromString("currentAY-09-25").DateTime!.Value,
                    ToDate = TokenisableDateTime.FromString("nextAY-07-31").DateTime,
                    EndPointAssessmentPrice = 500,
                    TrainingPrice = 6000
                }
            })
            .Create();

        // Do not publish the event, just set it in the context for later use in the test

        _scenarioContext.SetApprenticeshipCreatedEvent(approvalCreatedEvent);
    }

    [Given(@"An apprenticeship has been created as part of the approvals journey")]
    [Given(@"that an apprentice record has been approved by an employer previously")]
    public async Task GivenAnApprenticeshipHasBeenCreatedAsPartOfTheApprovalsJourney()
    {

        var approvalCreatedEvent = _fixture.Build<CommitmentsV2.Messages.Events.ApprenticeshipCreatedEvent>()
            .With(_ => _.TrainingCourseVersion, "1.0")
            .With(_ => _.IsOnFlexiPaymentPilot, true)
            .With(_ => _.Uln, _fixture.Create<long>().ToString)
            .With(_ => _.TrainingCode, _fixture.Create<int>().ToString)
            .With(_ => _.PriceEpisodes, new CommitmentsV2.Messages.Events.PriceEpisode[] {
                new CommitmentsV2.Messages.Events.PriceEpisode
                {
                    Cost = 6500,
                    FromDate = TokenisableDateTime.FromString("currentAY-09-25").DateTime!.Value,
                    ToDate = TokenisableDateTime.FromString("nextAY-07-31").DateTime,
                    EndPointAssessmentPrice = 500,
                    TrainingPrice = 6000
                }
            })
            .Create();

        await _testContext.TestFunction!.PublishEvent(approvalCreatedEvent);

        _scenarioContext.SetApprenticeshipCreatedEvent(approvalCreatedEvent);
    }

    [When(@"the Short Course has been approved by an employer")]
    public async Task GivenTheShortCourseHasBeenApprovedByAnEmployer()
    {
        var approvalCreatedEvent = _fixture.Build<ApprenticeshipCreatedEvent>()
            .With(_ => _.Uln, "123213")
            .With(x => x.LearningType, LearningType.ApprenticeshipUnit)
            .With(x => x.ProviderId, 10005001)
            .With(x => x.TrainingCode, "SC-ART1")
            .Create();

        await _testContext.TestFunction!.PublishEvent(approvalCreatedEvent);

        _scenarioContext.SetApprenticeshipCreatedEvent(approvalCreatedEvent);
    }

    [Given(@"A historic apprenticeship exists with only unapproved episodes")]
    public async Task GivenAHistoricApprenticeshipExistsWithOnlyUnapprovedEpisodes()
    {
        await SeedHistoricUnapprovedDraft();
    }

    [Given(@"A historic apprenticeship exists with only removed episodes")]
    public async Task GivenAHistoricApprenticeshipExistsWithOnlyRemovedEpisodes()
    {
        var (historicEvent, learnerKey) = await SeedHistoricUnapprovedDraft();

        var startDate = historicEvent.ActualStartDate!.Value;
        var academicYear = new TokenisableDateTime(startDate).AcademicYear();
        await _testContext.TestInnerApi.Delete($"/{historicEvent.ProviderId}/{learnerKey}?academicYear={academicYear}");
    }

    private async Task<(ApprenticeshipCreatedEvent HistoricEvent, Guid LearnerKey)> SeedHistoricUnapprovedDraft()
    {
        var uln = _fixture.Create<long>().ToString();

        var historicEvent = _fixture.Build<ApprenticeshipCreatedEvent>()
            .With(_ => _.TrainingCourseVersion, "1.0")
            .With(_ => _.IsOnFlexiPaymentPilot, true)
            .With(_ => _.Uln, uln)
            .With(_ => _.TrainingCode, _fixture.Create<int>().ToString)
            .With(_ => _.ActualStartDate, TokenisableDateTime.FromString("previousAY-09-25").DateTime)
            .With(_ => _.EndDate, TokenisableDateTime.FromString("currentAY-07-31").DateTime!.Value)
            .With(_ => _.PriceEpisodes, new PriceEpisode[] {
                new PriceEpisode
                {
                    Cost = 6500,
                    FromDate = TokenisableDateTime.FromString("previousAY-09-25").DateTime!.Value,
                    ToDate = TokenisableDateTime.FromString("currentAY-07-31").DateTime,
                    EndPointAssessmentPrice = 500,
                    TrainingPrice = 6000
                }
            })
            .Create();

        await _testContext.TestInnerApi.Post<CreateDraftApprenticeship, CreateDraftApprenticeshipLearningCommandResult>(
            $"/{historicEvent.ProviderId}/apprenticeships", historicEvent.BuildUpdateLearnerRequest());

        await using var dbConnection = new SqlConnection(_scenarioContext.GetDbConnectionString());
        var learnerKey = dbConnection.GetLearner(uln).Key;

        // reuses the existing "no apprenticeship" setup for the draft the "When" step will create - same learner,
        // fresh Ukprn/TrainingCode/dates, so it's created as a separate draft rather than updating the one seeded above
        GivenNoApprenticeshipExistsForLearnerWithUln(uln);

        return (historicEvent, learnerKey);
    }

    [Given(@"There is an apprenticeship with the following details")]
    public async Task GivenAnApprenticeshipHasBeenCreatedAsPartOfTheApprovalsJourney(Table table)
    {
        var row = table.Rows[0];
        var endDate = TokenisableDateTime.FromString(row["EndDate"]).DateTime!.Value;
        var trainingPrice = decimal.Parse(row["TrainingPrice"]);
        var epaPrice = decimal.Parse(row["EpaPrice"]);

        DateTime? actualStartDate = null;
        if (row.ContainsKey("StartDate") && !string.IsNullOrWhiteSpace(row["StartDate"]))
            actualStartDate = TokenisableDateTime.FromString(row["StartDate"]).DateTime!.Value;

        DateTime? plannedStartDate = null;
        if (row.ContainsKey("PlannedStartDate") && !string.IsNullOrWhiteSpace(row["PlannedStartDate"]))
            plannedStartDate = TokenisableDateTime.FromString(row["PlannedStartDate"]).DateTime!.Value;

        string? uln = null;
        if (row.ContainsKey("Uln") && !string.IsNullOrWhiteSpace(row["Uln"]))
            uln = row["Uln"];

        var approvalCreatedEvent = await _learningDataSeeder.CreateLearner(actualStartDate,  endDate, trainingPrice, epaPrice, plannedStartDate, uln);

        _scenarioContext.SetApprenticeshipCreatedEvent(approvalCreatedEvent);

        await using var dbConnection = new SqlConnection(_scenarioContext.GetDbConnectionString());
        var createdUln = _scenarioContext.GetApprenticeshipCreatedEvent().Uln;
        _scenarioContext.SetLearningKey(dbConnection.GetLearningKey(createdUln));
        _scenarioContext.SetLearnerKey(dbConnection.GetLearner(createdUln).Key);
    }

    [Then(@"an Apprenticeship record is created")]
    public async Task ThenAnApprenticeshipRecordIsCreated()
    {
        await WaitHelper.WaitForIt(async () => await ApprenticeshipRecordMatchesExpectation(), "Failed to find the apprenticeship record");

        await using var dbConnection = new SqlConnection(_testContext.SqlDatabase?.DatabaseInfo.ConnectionString);

        var learner = dbConnection.GetLearner(ApprovalCreatedEvent.Uln);
        var apprenticeship = dbConnection.GetLearningByLearnerKey(learner.Key);

        apprenticeship.Should().NotBeNull();
        learner.Uln.Should().Be(ApprovalCreatedEvent.Uln);
        learner.FirstName.Should().Be(ApprovalCreatedEvent.FirstName);
        learner.LastName.Should().Be(ApprovalCreatedEvent.LastName);
        apprenticeship.Key.Should().NotBe(Guid.Empty);
       
        var episode = (await dbConnection.GetAllAsync<ApprenticeshipEpisode>()).Last(x => x.LearningKey == apprenticeship.Key);
        episode.Should().NotBeNull();
        episode.Key.Should().NotBe(Guid.Empty);
        episode.Ukprn.Should().Be(ApprovalCreatedEvent.ProviderId);
        episode.EmployerAccountId.Should().Be(ApprovalCreatedEvent.AccountId);
        episode.FundingEmployerAccountId.Should().Be(ApprovalCreatedEvent.TransferSenderId);
        episode.LegalEntityName.Should().Be(ApprovalCreatedEvent.LegalEntityName);
        int.Parse(apprenticeship.TrainingCode).Should().Be(int.Parse(ApprovalCreatedEvent.TrainingCode));
        episode.ApprovalsApprenticeshipId.Should().Be(ApprovalCreatedEvent.ApprenticeshipId);

        var episodePrice = (await dbConnection.GetAllAsync<EpisodePrice>()).Last(x => x.EpisodeKey == episode.Key);
        episodePrice.Should().NotBeNull();
        episodePrice.StartDate.Should().BeSameDateAs(ApprovalCreatedEvent.ActualStartDate ?? ApprovalCreatedEvent.StartDate);
        episodePrice.EndDate.Should().BeSameDateAs(ApprovalCreatedEvent.EndDate);
        episodePrice.TotalPrice.Should().Be(ApprovalCreatedEvent.PriceEpisodes[0].Cost);

        _scenarioContext["Learning"] = apprenticeship;
        _scenarioContext["Episode"] = episode;
        _scenarioContext["EpisodePrice"] = episodePrice;
    }

    [Then("an Apprenticeship record is not created")]
    public async Task ThenAnApprenticeshipRecordIsNotCreated()
    {
        await WaitHelper.WaitForUnexpected(ApprenticeshipRecordMatchesExpectation, "Found unexpected apprenticeship record created.");
    }

    [Then(@"an ApprovedLearningCreatedEvent event is published")]
    public async Task ThenAnApprovedLearningCreatedEventIsPublished()
    {
        await WaitHelper.WaitForIt(
            () => _testContext.MessageSession.ReceivedEvents<Types.ApprovedLearningCreatedEvent>().Any(x => x.LearningKey == Apprenticeship.Key),
            $"Failed to find published {nameof(Types.ApprovedLearningCreatedEvent)} event");

        var publishedEvent = _testContext.MessageSession.ReceivedEvents<Types.ApprovedLearningCreatedEvent>().Single(x => x.LearningKey == Apprenticeship.Key);

        publishedEvent.LearnerKey.Should().Be(Apprenticeship.LearnerKey);
        publishedEvent.EpisodeKey.Should().Be(LatestEpisode.Key);
        publishedEvent.ApprovalsApprenticeshipId.Should().Be(ApprovalCreatedEvent.ApprenticeshipId);
        publishedEvent.Uln.Should().Be(ApprovalCreatedEvent.Uln);
        publishedEvent.Ukprn.Should().Be(ApprovalCreatedEvent.ProviderId);
        publishedEvent.Prices.Should().ContainSingle().Which.Key.Should().Be(LatestEpisodePrice.Key);
    }

    [When(@"the same approval is received again")]
    public async Task WhenTheSameApprovalIsReceivedAgain()
    {
        await _testContext.TestFunction!.PublishEvent(ApprovalCreatedEvent);
    }

    [Then(@"the apprenticeship is not duplicated")]
    public async Task ThenTheApprenticeshipIsNotDuplicated()
    {
        await using var dbConnection = new SqlConnection(_scenarioContext.GetDbConnectionString());
        dbConnection.GetAll<ApprenticeshipLearning>().Should().ContainSingle(x => x.LearnerKey == Apprenticeship.LearnerKey);
    }

    [Then(@"the ApprovedLearningCreatedEvent event is published again with the same keys")]
    public void ThenTheApprovedLearningCreatedEventIsPublishedAgainWithTheSameKeys()
    {
        var events = _testContext.MessageSession.ReceivedEvents<Types.ApprovedLearningCreatedEvent>().Where(x => x.Uln == ApprovalCreatedEvent.Uln).ToList();

        events.Should().HaveCount(2);
        events[1].Should().BeEquivalentTo(events[0]);
    }

    private async Task<bool> ApprenticeshipRecordMatchesExpectation()
    {
        await using var dbConnection = new SqlConnection(_testContext.SqlDatabase?.DatabaseInfo.ConnectionString);
        
        var apprenticeship = dbConnection.GetLearning(ApprovalCreatedEvent.Uln);
        
        return apprenticeship != null;
    }

    public CommitmentsV2.Messages.Events.ApprenticeshipCreatedEvent ApprovalCreatedEvent => _scenarioContext.GetApprenticeshipCreatedEvent();
    public DataAccess.Entities.Learning.ApprenticeshipLearning Apprenticeship => (DataAccess.Entities.Learning.ApprenticeshipLearning)_scenarioContext["Learning"];
    public ApprenticeshipEpisode LatestEpisode => (ApprenticeshipEpisode)_scenarioContext["Episode"];
    public EpisodePrice LatestEpisodePrice => (EpisodePrice)_scenarioContext["EpisodePrice"];
}

