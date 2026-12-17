using System.Security.Cryptography;
using System.Text;

namespace uchat.App.Services.Crypto;

/// <summary>
/// Wraps AES-256-GCM so callers don't have to deal with nonces, tags, or byte slicing.
/// Wire format: [12-byte random nonce][16-byte auth tag][ciphertext].
/// </summary>
internal static class SymmetricCipher
{
    public static byte[] Encrypt(byte[] plaintext, byte[] key)
    {
        // A fresh random nonce is mandatory for every encryption with the same key.
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[AesGcm.TagByteSizes.MaxSize];

        using var aes = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        return [.. nonce, .. tag, .. ciphertext];
    }

    public static byte[] Decrypt(byte[] combined, byte[] key)
    {
        var nonceSize = AesGcm.NonceByteSizes.MaxSize;
        var tagSize = AesGcm.TagByteSizes.MaxSize;

        if (combined.Length < nonceSize + tagSize)
        {
            throw new CryptographicException("Invalid ciphertext payload.");
        }

        var nonce = combined.AsSpan(0, nonceSize);
        var tag = combined.AsSpan(nonceSize, tagSize);
        var ciphertext = combined.AsSpan(nonceSize + tagSize);
        var plaintext = new byte[ciphertext.Length];

        // AES-GCM verifies the tag before returning plaintext, so any tampering throws immediately.
        using var aes = new AesGcm(key, tagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        return plaintext;
    }

    public static string EncryptText(string plaintext, byte[] key) =>
        Convert.ToBase64String(Encrypt(Encoding.UTF8.GetBytes(plaintext), key));

    public static string DecryptText(string payloadBase64, byte[] key) =>
        Encoding.UTF8.GetString(Decrypt(Convert.FromBase64String(payloadBase64), key));
}
