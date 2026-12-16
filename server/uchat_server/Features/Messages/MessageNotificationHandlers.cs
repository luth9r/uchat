using uchat.Contracts;
using uchat_server.Domain.Messages;
using uchat_server.Infrastructure.Networking;

namespace uchat_server.Features.Messages;

public static class MessageNotificationHandler
{
    public static Task Handle(
        MessageSentDomainEvent domainEvent,
        IPushNotifier notifier,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public static Task Handle(
        MessageEditedDomainEvent domainEvent,
        IPushNotifier notifier,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public static Task Handle(
        MessageDeletedDomainEvent domainEvent,
        IPushNotifier notifier,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public static Task Handle(
        MessageReactionUpdatedDomainEvent domainEvent,
        IPushNotifier notifier,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
