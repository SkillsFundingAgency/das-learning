using AutoFixture;
using FluentAssertions;
using NUnit.Framework;
using SFA.DAS.Learning.DataAccess.Entities.Learning;
using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Types;
using System.Linq;
using ApprovedLearningCreatedEvent = SFA.DAS.Learning.Domain.Events.ApprovedLearningCreatedEvent;

namespace SFA.DAS.Learning.Domain.UnitTests.Events;

[TestFixture]
public class WhenCreatingAnApprovedLearningCreatedEvent
{
    private readonly Fixture _fixture = new();

    [Test]
    public void ThenItHasTheFullStateOfTheGivenEpisodeAndLearner()
    {
        var episode = _fixture.Create<ApprenticeshipEpisode>();
        var otherEpisode = _fixture.Create<ApprenticeshipEpisode>();
        var learning = _fixture.Build<DataAccess.Entities.Learning.ApprenticeshipLearning>()
            .With(x => x.Episodes, [episode, otherEpisode])
            .Create();
        var learner = _fixture.Create<Learner>();

        var learningModel = ApprenticeshipLearningDomainModel.Get(learning);
        var episodeModel = learningModel.Episodes.Single(x => x.Key == episode.Key);

        var result = ApprovedLearningCreatedEvent.From(learningModel, episodeModel, LearnerDomainModel.Get(learner));

        result.Should().BeEquivalentTo(new ApprovedLearningCreatedEvent
        {
            LearnerKey = learner.Key,
            LearningKey = learning.Key,
            EpisodeKey = episode.Key,
            ApprovalsApprenticeshipId = episode.ApprovalsApprenticeshipId,
            Uln = learner.Uln,
            DateOfBirth = learner.DateOfBirth,
            LearnerRef = episode.LearnerRef,
            Ukprn = episode.Ukprn,
            TrainingCode = learning.TrainingCode,
            EmployerAccountId = episode.EmployerAccountId!.Value,
            FundingAccountId = episode.FundingEmployerAccountId!.Value,
            LegalEntityName = episode.LegalEntityName,
            EmployerType = episode.EmployerType,
            Prices = episode.Prices.Select(x => new LearningEpisodePrice
            {
                Key = x.Key,
                StartDate = x.StartDate,
                EndDate = x.EndDate,
                TrainingPrice = x.TrainingPrice,
                EndPointAssessmentPrice = x.EndPointAssessmentPrice,
                TotalPrice = x.TotalPrice
            }).ToList(),
            WithdrawalDate = episode.WithdrawalDate,
            CompletionDate = episode.CompletionDate,
            AchievementDate = episode.AchievementDate,
            PauseDate = episode.PauseDate,
            HasEHCP = learner.HasEHCP,
            IsCareLeaver = learner.IsCareLeaver,
            CareLeaverEmployerConsentGiven = learner.CareLeaverEmployerConsentGiven,
            BreaksInLearning = episode.BreaksInLearning.Select(x => new LearningEpisodeBreakInLearning
            {
                StartDate = x.StartDate,
                EndDate = x.EndDate,
                PriorPeriodExpectedEndDate = x.PriorPeriodExpectedEndDate
            }).ToList()
        });
    }
}
