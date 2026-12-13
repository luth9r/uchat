namespace uchat_server.Infrastructure.Networking;

public interface IPushNotifier
{
    Task NotifyChatAsync(Guid chatId, string eventType, object payload, CancellationToken cancellationToken = default);
    Task DisconnectUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
