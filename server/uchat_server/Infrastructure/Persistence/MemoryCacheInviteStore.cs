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
            AbsoluteExpiration = new DateTimeOffset(expiresUtc),
        };

        lock (_gate)
        {
            cache.Set(BuildKey(invite.Type, invite.Code), invite, options);
        }
    }

    public bool TryStoreWithDailyQuota(Invite invite, int dailyLimit, DateTime utcNow, out int? remainingToday)
    {
        remainingToday = null;
        var inviteExpiresUtc = DateTime.SpecifyKind(invite.ExpiresAtUtc, DateTimeKind.Utc);
        var inviteTtl = inviteExpiresUtc - utcNow;
        var inviteOptions = inviteTtl > TimeSpan.Zero
            ? new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = inviteTtl }
            : new MemoryCacheEntryOptions { AbsoluteExpiration = new DateTimeOffset(inviteExpiresUtc) };

        lock (_gate)
        {
            if (invite.Type == InviteType.Registration && invite.IssuerUserId is { } issuerId && dailyLimit > 0)
            {
                var quotaKey = BuildDailyQuotaKey(invite.Type, issuerId, utcNow);
                var currentCount = cache.TryGetValue<int>(quotaKey, out var count) ? count : 0;
                if (currentCount >= dailyLimit)
                {
                    remainingToday = 0;
                    return false;
                }

                var nextCount = currentCount + 1;
                var nextMidnightUtc = DateTime.SpecifyKind(utcNow.Date.AddDays(1), DateTimeKind.Utc);
                var quotaTtl = nextMidnightUtc - utcNow;
                cache.Set(quotaKey, nextCount, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = quotaTtl > TimeSpan.Zero ? quotaTtl : TimeSpan.FromMinutes(1),
                });
                remainingToday = Math.Max(0, dailyLimit - nextCount);
            }

            cache.Set(BuildKey(invite.Type, invite.Code), invite, inviteOptions);
            return true;
        }
    }

    public int GetRemainingDailyQuota(Guid issuerUserId, InviteType type, int dailyLimit, DateTime utcNow)
    {
        if (dailyLimit <= 0)
        {
            return 0;
        }

        lock (_gate)
        {
            var quotaKey = BuildDailyQuotaKey(type, issuerUserId, utcNow);
            var currentCount = cache.TryGetValue<int>(quotaKey, out var count) ? count : 0;
            return Math.Max(0, dailyLimit - currentCount);
        }
    }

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

    private static string BuildDailyQuotaKey(InviteType type, Guid issuerUserId, DateTime utcNow) =>
        $"invite-quota:{type}:{issuerUserId:N}:{utcNow:yyyy-MM-dd}";
}
