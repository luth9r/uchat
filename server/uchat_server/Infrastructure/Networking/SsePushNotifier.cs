using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Persistence;

namespace uchat_server.Infrastructure.Networking;

public sealed record SseEvent(Guid Id, Guid ChatId, string EventType, object Payload);

public sealed class SsePushNotifier(IServiceScopeFactory scopeFactory, ISessionStore sessionStore) : IPushNotifier
{
    private const int MaxBufferedEventsPerConnection = 256;
    private static readonly TimeSpan KeepaliveInterval = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan DisconnectGracePeriod = TimeSpan.FromSeconds(30);
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, Channel<SseEvent>>> _connections = new();

    public async Task StreamToResponseAsync(
        Guid userId,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        response.Headers.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        response.Headers.Connection = "keep-alive";

        var connectionId = Guid.NewGuid();
        var activeToken = sessionStore.GetActiveToken(userId);
        var channel = Channel.CreateBounded<SseEvent>(new BoundedChannelOptions(MaxBufferedEventsPerConnection)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.DropOldest,
        });

        var userChannels = _connections.GetOrAdd(userId, _ => new ConcurrentDictionary<Guid, Channel<SseEvent>>());
        userChannels[connectionId] = channel;

        try
        {
            await response.WriteAsync(": connected\n\n", cancellationToken);
            await response.Body.FlushAsync(cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                using var keepaliveCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                keepaliveCts.CancelAfter(KeepaliveInterval);

                try
                {
                    if (!await channel.Reader.WaitToReadAsync(keepaliveCts.Token))
                    {
                        break;
                    }

                    while (channel.Reader.TryRead(out var sseEvent))
                    {
                        var data = JsonSerializer.Serialize(new { sseEvent.ChatId, sseEvent.Payload });
                        var frame = $"id: {sseEvent.Id}\nevent: {sseEvent.EventType}\ndata: {data}\n\n";

                        await response.WriteAsync(frame, cancellationToken);
                    }

                    await response.Body.FlushAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    sessionStore.Touch(userId);
                    await response.WriteAsync(": keepalive\n\n", cancellationToken);
                    await response.Body.FlushAsync(cancellationToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            channel.Writer.TryComplete();
            userChannels.TryRemove(connectionId, out _);
            if (userChannels.IsEmpty && _connections.TryRemove(userId, out _))
            {
                if (!string.IsNullOrEmpty(activeToken))
                {
                    _ = RevokeAfterGracePeriodAsync(userId, activeToken);
                }
            }
        }
    }

    private async Task RevokeAfterGracePeriodAsync(Guid userId, string expectedToken)
    {
        await Task.Delay(DisconnectGracePeriod);
        if (!_connections.ContainsKey(userId))
        {
            sessionStore.RevokeIfMatching(userId, expectedToken);
        }
    }

    public async Task NotifyChatAsync(
        Guid chatId,
        string eventType,
        object payload,
        CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var memberIds = await db.ChatMembers
            .Where(m => m.ChatId == chatId)
            .Select(m => m.UserId)
            .ToListAsync(cancellationToken);

        var sseEvent = new SseEvent(Guid.NewGuid(), chatId, eventType, payload);

        foreach (var memberId in memberIds)
        {
            if (!_connections.TryGetValue(memberId, out var userChannels))
            {
                continue;
            }

            foreach (var (_, channel) in userChannels)
            {
                channel.Writer.TryWrite(sseEvent);
            }
        }
    }

    public Task DisconnectUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (_connections.TryRemove(userId, out var userChannels))
        {
            var revokedEvent = new SseEvent(Guid.NewGuid(), Guid.Empty, ChatEventTypes.SessionRevoked, new { userId });
            foreach (var (_, channel) in userChannels)
            {
                channel.Writer.TryWrite(revokedEvent);
                channel.Writer.TryComplete();
            }
        }

        return Task.CompletedTask;
    }
}
