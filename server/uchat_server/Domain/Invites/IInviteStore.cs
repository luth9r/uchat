using uchat.Contracts;
using uchat_server.Domain.Common;

namespace uchat_server.Domain.Invites;

public interface IInviteStore
{
    void Store(Invite invite);

    Result<Invite> TryConsume(
        string code,
        InviteType expectedType,
        Guid consumerUserId,
        DateTime utcNow);
}
