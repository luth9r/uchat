using uchat_server.Domain.Common;

namespace uchat_server.Domain.Users;

public static class UserErrors
{
    public static readonly Error NotFound =
        Error.NotFound("User.NotFound", "User was not found.");

    public static readonly Error EmptyPasswordHash =
        Error.Validation("User.EmptyPasswordHash", "Password hash must not be empty.");

    public static readonly Error PasswordHashTooLong =
        Error.Validation("User.PasswordHashTooLong", $"Password hash must not exceed {DomainConstraints.PasswordHashMaxLength} characters.");

    public static readonly Error EmptyPublicKey =
        Error.Validation("User.EmptyPublicKey", "Public key must not be empty.");

    public static readonly Error PublicKeyTooLong =
        Error.Validation("User.PublicKeyTooLong", $"Public key must not exceed {DomainConstraints.PublicKeyMaxLength} characters.");

    public static readonly Error EmptyEncryptedPrivateKey =
        Error.Validation("User.EmptyEncryptedPrivateKey", "Encrypted private key must not be empty.");

    public static readonly Error EncryptedPrivateKeyTooLong =
        Error.Validation("User.EncryptedPrivateKeyTooLong", $"Encrypted private key must not exceed {DomainConstraints.EncryptedPrivateKeyMaxLength} characters.");

    public static readonly Error InvalidCredentials =
        Error.Unauthorized("User.InvalidCredentials", "Invalid credentials.");
}

public sealed class User : Entity
{
    private User()
    {
    }

    private User(string passwordHash, string publicKey, string encryptedPrivateKey)
    {
        PasswordHash = passwordHash;
        PublicKey = publicKey;
        EncryptedPrivateKey = encryptedPrivateKey;
    }

    public string PasswordHash { get; private set; } = string.Empty;
    public string PublicKey { get; private set; } = string.Empty;
    public string EncryptedPrivateKey { get; private set; } = string.Empty;

    public static Result<User> Create(
        string passwordHash,
        string publicKey,
        string encryptedPrivateKey) =>
        throw new NotImplementedException();

    public Result ChangePassword(string newPasswordHash, string newEncryptedPrivateKey) =>
        throw new NotImplementedException();
}
