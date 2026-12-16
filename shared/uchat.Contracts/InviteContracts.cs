namespace uchat.Contracts;

public sealed record CreateInviteRequest(InviteType Type, int TtlMinutes = 1440);

public sealed record CreateInviteResponse(
    Guid InviteId,
    string Code,
    string InviteUri,
    InviteType Type,
    DateTime ExpiresAtUtc,
    int? RemainingToday = null);

public sealed record InviteQuotaResponse(
    int DailyRegistrationLimit,
    int RemainingRegistrationToday);

public sealed record AcceptChatInviteRequest(string Code);

public sealed record AcceptChatInviteResponse(
    Guid ChatId,
    Guid PeerUserId,
    string PeerPublicKey);
