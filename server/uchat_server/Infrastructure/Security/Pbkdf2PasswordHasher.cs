using System.Security.Cryptography;
using uchat_server.Domain.Users;

namespace uchat_server.Infrastructure.Security;

public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 100_000;

    public string Hash(string clientAuthHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientAuthHash);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(
            clientAuthHash,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);

        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public bool Verify(string clientAuthHash, string storedPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(clientAuthHash) || string.IsNullOrWhiteSpace(storedPasswordHash))
        {
            return false;
        }

        var parts = storedPasswordHash.Split('.');
        if (parts.Length != 2)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[0]);
            var expectedKey = Convert.FromBase64String(parts[1]);

            var actualKey = Rfc2898DeriveBytes.Pbkdf2(
                clientAuthHash,
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                expectedKey.Length);

            return CryptographicOperations.FixedTimeEquals(actualKey, expectedKey);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
