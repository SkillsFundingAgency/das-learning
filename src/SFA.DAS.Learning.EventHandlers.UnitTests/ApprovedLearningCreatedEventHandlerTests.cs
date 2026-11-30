using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Learning.Domain.Events;

namespace SFA.DAS.Learning.MessageHandlers.UnitTests;

public class ApprovedLearningCreatedEventHandlerTests
{
    private IFixture _fixture;
    private Mock<IMessageSession> _messageSession;
    private ApprovedLearningCreatedEventHandler _handler;

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
        _messageSession = new Mock<IMessageSession>();
        _handler = new ApprovedLearningCreatedEventHandler(_messageSession.Object, Mock.Of<ILogger<ApprovedLearningCreatedEventHandler>>());
    }

    [Test]
    public async Task Handle_PublishesApprovedLearningCreatedEvent()
    {
        var domainEvent = _fixture.Create<ApprovedLearningCreatedEvent>();
        object? published = null;
        _messageSession
            .Setup(x => x.Publish(It.IsAny<object>(), It.IsAny<PublishOptions>(), It.IsAny<CancellationToken>()))
            .Callback<object, PublishOptions, CancellationToken>((message, _, _) => published = message);

        await _handler.Handle(domainEvent);

        _messageSession.Verify(x => x.Publish(It.IsAny<object>(), It.IsAny<PublishOptions>(), It.IsAny<CancellationToken>()), Times.Once);
        published.Should().BeOfType<Types.ApprovedLearningCreatedEvent>()
            .Which.Should().BeEquivalentTo(domainEvent);
    }
}
