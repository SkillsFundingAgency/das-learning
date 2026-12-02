using AutoFixture;
using FluentAssertions;
using NUnit.Framework;
using SFA.DAS.Learning.Domain.Apprenticeship;
using SFA.DAS.Learning.Domain.UnitTests.Helpers;
using SFA.DAS.Learning.Enums;
using SFA.DAS.Learning.Models.UpdateModels;
using System.Collections.Generic;

namespace SFA.DAS.Learning.Domain.UnitTests.ApprenticeshipLearning;

public class WhenUpdatingLearnerRef
{
    private Fixture _fixture;

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
    }

    [Test]
    public void AndTheEpisodeHasNoLearnerRef_ThenItIsStoredAndTheChangeReported()
    {
        var learningDomainModel = GetLearningDomainModel(string.Empty);
        var updateModel = GetLearnerUpdateModel(learningDomainModel, "L-REF-001");

        var result = learningDomainModel.Update(updateModel);

        result.Should().Contain(LearningUpdateChanges.LearnerRef);
        learningDomainModel.LatestEpisode.LearnerRef.Should().Be("L-REF-001");
    }

    [Test]
    public void AndADifferentLearnerRefIsProvided_ThenItIsStoredAndTheChangeReported()
    {
        var learningDomainModel = GetLearningDomainModel("L-REF-001");
        var updateModel = GetLearnerUpdateModel(learningDomainModel, "L-REF-002");

        var result = learningDomainModel.Update(updateModel);

        result.Should().Contain(LearningUpdateChanges.LearnerRef);
        learningDomainModel.LatestEpisode.LearnerRef.Should().Be("L-REF-002");
    }

    [TestCase("L-REF-001")]
    [TestCase("l-ref-001")]
    public void AndTheSameLearnerRefIsProvided_ThenNoChangeIsReported(string learnerRef)
    {
        var learningDomainModel = GetLearningDomainModel("L-REF-001");
        var updateModel = GetLearnerUpdateModel(learningDomainModel, learnerRef);

        var result = learningDomainModel.Update(updateModel);

        result.Should().NotContain(LearningUpdateChanges.LearnerRef);
        learningDomainModel.LatestEpisode.LearnerRef.Should().Be("L-REF-001");
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase(null)]
    public void AndNoLearnerRefIsProvided_ThenTheStoredOneIsKeptAndNoChangeIsReported(string? learnerRef)
    {
        var learningDomainModel = GetLearningDomainModel("L-REF-001");
        var updateModel = GetLearnerUpdateModel(learningDomainModel, learnerRef);

        var result = learningDomainModel.Update(updateModel);

        result.Should().NotContain(LearningUpdateChanges.LearnerRef);
        learningDomainModel.LatestEpisode.LearnerRef.Should().Be("L-REF-001");
    }

    private LearnerDomainModel GetLearnerDomainModel()
    {
        var entity = _fixture.Create<DataAccess.Entities.Learning.Learner>();
        return LearnerDomainModel.Get(entity);
    }

    private ApprenticeshipLearningDomainModel GetLearningDomainModel(string learnerRef)
    {
        var entity = _fixture.Create<DataAccess.Entities.Learning.ApprenticeshipLearning>();
        var episode = _fixture.Create<DataAccess.Entities.Learning.ApprenticeshipEpisode>();

        episode.LearnerRef = learnerRef;

        entity.Episodes = new List<DataAccess.Entities.Learning.ApprenticeshipEpisode> { episode };
        return ApprenticeshipLearningDomainModel.Get(entity);
    }

    private LearningUpdateContext GetLearnerUpdateModel(ApprenticeshipLearningDomainModel domainModel, string? learnerRef)
    {
        var updateModel = LearningUpdateModelHelper.CreateUpdateModel(domainModel.GetEntity(), GetLearnerDomainModel().GetEntity());
        updateModel.LearnerRef = learnerRef!;
        return updateModel;
    }
}
