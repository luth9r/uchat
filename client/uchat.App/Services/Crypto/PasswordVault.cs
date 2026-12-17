using System.Security.Cryptography;
using System.Text;

namespace uchat.App.Services.Crypto;

/// <summary>
/// Turns the user's master password into:
/// 1) a deterministic auth hash for server login, and
/// 2) an encryption key to lock/unlock the user's private keys stored on the server.
/// </summary>
internal static class PasswordVault
{
    private const int Pbkdf2Iterations = 100_000;
    private const int KeySizeBytes = 32;
    private const int SaltSizeBytes = 16;

    // Fixed domain-separated salt for login auth so the same password always produces the same login hash.
    private static readonly byte[] AuthSalt = Encoding.UTF8.GetBytes("uchat-client-auth-v1");

    public static string DeriveAuthHash(string masterPassword)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(masterPassword);
        return Convert.ToBase64String(DeriveKey(masterPassword, AuthSalt));
    }

    // Locks private key bytes with a fresh random salt + AES-256-GCM.
    // Output format: Base64([16-byte salt][AES-GCM payload]).
    public static string Protect(byte[] secretBytes, string masterPassword)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var masterKey = DeriveKey(masterPassword, salt);
        try
        {
            var encrypted = SymmetricCipher.Encrypt(secretBytes, masterKey);
            return Convert.ToBase64String([.. salt, .. encrypted]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(masterKey);
        }
    }

    public static byte[] Unprotect(string payloadBase64, string masterPassword)
    {
        var payload = Convert.FromBase64String(payloadBase64);
        if (payload.Length <= SaltSizeBytes)
        {
            throw new CryptographicException("Invalid encrypted private key payload.");
        }

        var salt = payload[..SaltSizeBytes];
        var encrypted = payload[SaltSizeBytes..];
        var masterKey = DeriveKey(masterPassword, salt);
        try
        {
            return SymmetricCipher.Decrypt(encrypted, masterKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(masterKey);
        }
    }

    private static byte[] DeriveKey(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, KeySizeBytes);
}
