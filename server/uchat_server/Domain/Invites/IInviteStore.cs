using uchat.Contracts;
using uchat_server.Domain.Common;

namespace uchat_server.Domain.Invites;

public interface IInviteStore
{
    void Store(Invite invite);

    bool TryStoreWithDailyQuota(Invite invite, int dailyLimit, DateTime utcNow, out int? remainingToday);

    int GetRemainingDailyQuota(Guid issuerUserId, InviteType type, int dailyLimit, DateTime utcNow);

    Result<Invite> TryConsume(
        string code,
        InviteType expectedType,
        Guid consumerUserId,
        DateTime utcNow);
}
