using NSubstitute;
using uchat.Contracts;
using uchat_server.Domain.Messages;
using uchat_server.Features.Messages;
using uchat_server.Infrastructure.Networking;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class MessageNotificationHandlerTests
{
    private readonly IPushNotifier _notifier = Substitute.For<IPushNotifier>();

    [Fact]
    public async Task Handle_MessageSent_NotifiesChatWithSentEvent()
    {
        var domainEvent = new MessageSentDomainEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            TestFakers.DefaultUtcNow);

        await MessageNotificationHandler.Handle(domainEvent, _notifier, CancellationToken.None);

        await _notifier.Received(1).NotifyChatAsync(
            domainEvent.ChatId,
            ChatEventTypes.MessageSent,
            Arg.Any<object>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MessageEdited_NotifiesChatWithEditedEvent()
    {
        var domainEvent = new MessageEditedDomainEvent(Guid.NewGuid(), Guid.NewGuid());

        await MessageNotificationHandler.Handle(domainEvent, _notifier, CancellationToken.None);

        await _notifier.Received(1).NotifyChatAsync(
            domainEvent.ChatId,
            ChatEventTypes.MessageEdited,
            Arg.Any<object>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MessageDeleted_NotifiesChatWithDeletedEvent()
    {
        var domainEvent = new MessageDeletedDomainEvent(Guid.NewGuid(), Guid.NewGuid());

        await MessageNotificationHandler.Handle(domainEvent, _notifier, CancellationToken.None);

        await _notifier.Received(1).NotifyChatAsync(
            domainEvent.ChatId,
            ChatEventTypes.MessageDeleted,
            Arg.Any<object>(),
            Arg.Any<CancellationToken>());
    }
}
