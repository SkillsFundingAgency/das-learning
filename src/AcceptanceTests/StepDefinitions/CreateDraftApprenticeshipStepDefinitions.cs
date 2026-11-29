using AutoFixture;
using Dapper.Contrib.Extensions;
using Microsoft.Data.SqlClient;
using SFA.DAS.Learning.AcceptanceTests.Helpers;
using SFA.DAS.Learning.Command.CreateDraftApprenticeshipLearning;
using SFA.DAS.Learning.Command.UpdateLearner;
using SFA.DAS.Learning.Enums;
using SFA.DAS.Learning.InnerApi.Requests.Apprenticeships;
using System;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace SFA.DAS.Learning.AcceptanceTests.StepDefinitions;

[Binding]
public class CreateDraftApprenticeshipStepDefinitions
{
    private readonly ScenarioContext _scenarioContext;
    private readonly TestContext _testContext;
    private readonly Fixture _fixture;

    public CreateDraftApprenticeshipStepDefinitions(ScenarioContext scenarioContext, TestContext testContext)
    {
        _scenarioContext = scenarioContext;
        _testContext = testContext;
        _fixture = new Fixture();
    }

    [Given(@"CreateDraftApprenticeship is called with apprenticeship details")]
    [When(@"CreateDraftApprenticeship is called with apprenticeship details")]
    public async Task WhenCreateDraftApprenticeshipIsCalledWithApprenticeshipDetails()
    {
        var createdEvent = _scenarioContext.GetApprenticeshipCreatedEvent();// this may or may not have been sent
        var updateRequest = _scenarioContext.GetUpdateLearnerRequest();
        var ukprn = createdEvent.ProviderId;
        var response = await _testContext.TestInnerApi.PostWithResponseCode<CreateDraftApprenticeship, CreateDraftApprenticeshipLearningCommandResult>($"/{ukprn}/apprenticeships", updateRequest);
        _scenarioContext.SetCreateDraftApprenticeshipLearningResult(response);
    }

    [Then(@"the CreateDraftApprenticeship endpoint should return a (.*)")]
    public void ThenTheCreateDraftApprenticeshipEndpointShouldReturnA(int expectedStatusCode)
    {
        (var result, var statusCode) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();
        statusCode.Should().Be((HttpStatusCode)expectedStatusCode);
    }

    [Then(@"the CreateDraftApprenticeship response says the learner is (not )?paid by DAS")]
    public void ThenTheCreateDraftApprenticeshipResponseSaysTheLearnerIsPaidByDas(string not)
    {
        var (result, _) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();

        result!.IsPaidByDas.Should().Be(string.IsNullOrEmpty(not));
    }

    [Then(@"the draft apprenticeship should be created")]
    public async Task ThenTheDraftApprenticeshipShouldBeCreated()
    {
        var (result, _) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();

        await using var dbConnection = new SqlConnection(_scenarioContext.GetDbConnectionString());
        var createdLearning = dbConnection.GetLearningByKey(result!.LearningKey);

        createdLearning.Should().NotBeNull();

        var createdEpisode = createdLearning.Episodes.SingleOrDefault();

        createdEpisode.Should().NotBeNull();
        createdEpisode!.IsApproved.Should().BeFalse();
    }

    [Then(@"the draft apprenticeship should be withdrawn on (.*)")]
    public async Task ThenTheDraftApprenticeshipShouldBeWithdrawnOn(TokenisableDateTime expectedWithdrawalDate)
    {
        var (result, _) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();

        await using var dbConnection = new SqlConnection(_scenarioContext.GetDbConnectionString());
        var learning = dbConnection.GetLearningByKey(result!.LearningKey);

        learning.Episodes.Single().WithdrawalDate.Should().Be(expectedWithdrawalDate.DateTime);
    }

    [Then(@"the CreateDraftApprenticeship response should (not )?include a Withdrawal change")]
    public void ThenTheCreateDraftApprenticeshipResponseShouldIncludeAWithdrawalChange(string not)
    {
        var (result, _) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();

        if (string.IsNullOrEmpty(not)) result!.Changes.Should().Contain(LearningUpdateChanges.Withdrawal);
        else result!.Changes.Should().NotContain(LearningUpdateChanges.Withdrawal);
    }

    [Then(@"the CreateDraftApprenticeship response should (not )?include a NewApprenticeshipLearner change")]
    public void ThenTheCreateDraftApprenticeshipResponseShouldIncludeANewApprenticeshipLearnerChange(string not)
    {
        var (result, _) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();

        if (string.IsNullOrEmpty(not)) result!.Changes.Should().Contain(LearningUpdateChanges.NewApprenticeshipLearner);
        else result!.Changes.Should().NotContain(LearningUpdateChanges.NewApprenticeshipLearner);
    }

    [Then(@"the CreateDraftApprenticeship response says the start date change needs further approval")]
    public void ThenTheCreateDraftApprenticeshipResponseSaysTheStartDateChangeNeedsFurtherApproval()
    {
        var (result, _) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();
        var createdEvent = _scenarioContext.GetApprenticeshipCreatedEvent();

        result!.ChangeDetails.Should().Contain(x => x.ChangeType == LearningUpdateChanges.StartDate && x.RequiresApproval);
        result.FurtherApprovalNeeded.Should().BeTrue();
        result.IsApproved.Should().BeTrue();
        result.ApprovalsApprenticeshipId.Should().Be(createdEvent.ApprenticeshipId);
    }

    [Then(@"the CreateDraftApprenticeship response should (not )?include a ForceEarningsSync change")]
    public void ThenTheCreateDraftApprenticeshipResponseShouldIncludeAForceEarningsSyncChange(string not)
    {
        var (result, _) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();

        if (string.IsNullOrEmpty(not)) result!.Changes.Should().Contain(LearningUpdateChanges.ForceEarningsSync);
        else result!.Changes.Should().NotContain(LearningUpdateChanges.ForceEarningsSync);
    }

    [Then(@"the CreateDraftApprenticeship response should include the LearnerKey")]
    public async Task ThenTheCreateDraftApprenticeshipResponseShouldIncludeTheLearnerKey()
    {
        var (result, _) = _scenarioContext.GetCreateDraftApprenticeshipLearningResult();

        await using var dbConnection = new SqlConnection(_scenarioContext.GetDbConnectionString());
        var learning = dbConnection.GetLearningByKey(result!.LearningKey);

        learning.LearnerKey.Should().NotBeEmpty();
        result.LearnerKey.Should().Be(learning.LearnerKey);
    }

}
