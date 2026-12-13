namespace uchat.Contracts;

public sealed record RegisterRequest(
    string InviteCode,
    string ClientAuthHash,
    string PublicKey,
    string EncryptedPrivateKey);

public sealed record LoginRequest(Guid UserId, string ClientAuthHash);

public sealed record AuthResponse(
    Guid UserId,
    string SessionToken,
    string PublicKey,
    string EncryptedPrivateKey);

public sealed record ChangePasswordRequest(
    string CurrentClientAuthHash,
    string NewClientAuthHash,
    string NewEncryptedPrivateKey);

public sealed record ChangePasswordResponse(string NewSessionToken);
