using Microsoft.Extensions.Caching.Memory;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Invites;

namespace uchat_server.Infrastructure.Persistence;

public sealed class MemoryCacheInviteStore(IMemoryCache cache) : IInviteStore
{
    private readonly Lock _gate = new();

    public void Store(Invite invite)
    {
        var expiresUtc = DateTime.SpecifyKind(invite.ExpiresAtUtc, DateTimeKind.Utc);
        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpiration = new DateTimeOffset(expiresUtc)
        };

        lock (_gate)
        {
            cache.Set(BuildKey(invite.Type, invite.Code), invite, options);
        }
    }

    public bool TryStoreWithDailyQuota(Invite invite, int dailyLimit, DateTime utcNow, out int? remainingToday) =>
        throw new NotImplementedException();

    public int GetRemainingDailyQuota(Guid issuerUserId, InviteType type, int dailyLimit, DateTime utcNow) =>
        throw new NotImplementedException();

    public Result<Invite> TryConsume(
        string code,
        InviteType expectedType,
        Guid consumerUserId,
        DateTime utcNow)
    {
        var key = BuildKey(expectedType, code.Trim());

        lock (_gate)
        {
            if (!cache.TryGetValue<Invite>(key, out var invite) || invite is null)
            {
                return InviteErrors.NotFound;
            }

            var consumeResult = invite.Consume(consumerUserId, utcNow);
            if (consumeResult.IsFailure)
            {
                if (consumeResult.Error == InviteErrors.Expired)
                {
                    cache.Remove(key);
                }

                return consumeResult.Error;
            }

            cache.Remove(key);
            return invite;
        }
    }

    private static string BuildKey(InviteType type, string code) => $"invite:{type}:{code}";
}
