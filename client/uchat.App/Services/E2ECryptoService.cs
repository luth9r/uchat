using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using uchat.App.Services.Crypto;

namespace uchat.App.Services;

/// <summary>
/// High-level facade for end-to-end encryption.
/// Combines classical ECDH (P-256) with post-quantum ML-KEM-768 so chats stay safe
/// even if either algorithm is broken in the future.
/// </summary>
public static class E2ECryptoService
{
    private const int SharedKeyBytes = 32;
    private static readonly byte[] HybridHkdfInfo = Encoding.UTF8.GetBytes("uchat-hybrid-p256-mlkem768-v1");
    private static readonly string[] SafetyEmojis =
    [
        "🔐", "🛡️", "🔑", "🛰️", "🧭", "⚡", "🔥", "🌊",
        "🌙", "⭐", "💎", "🧊", "🦊", "🦉", "🐋", "🦋",
        "🍀", "🌵", "🌋", "🏔️", "🚀", "🛸", "🎯", "🎲",
        "🧩", "🔮", "⚓", "🪐", "🌈", "🎵", "🧬", "🪙",
    ];

    private sealed record ChatKeyExchangePayload(string PeerCapsule, string SelfCapsule, string WrappedPqSecret, int Version = 1);

    // Produces the login hash sent to the server (the raw master password never leaves the client).
    public static string DeriveClientAuthHash(string masterPassword) =>
        PasswordVault.DeriveAuthHash(masterPassword);

    // Called once on registration: creates a hybrid key pair and encrypts the private keys with the master password.
    public static (HybridKeyPair KeyPair, string PublicKeyBase64, string EncryptedPrivateKeyBase64) CreateAccountKeys(
        string masterPassword)
    {
        var keyPair = HybridKeyPair.Generate();
        try
        {
            var privateKeyBytes = keyPair.ExportPrivateKeyBytes();
            try
            {
                var encryptedPrivateKey = PasswordVault.Protect(privateKeyBytes, masterPassword);
                return (keyPair, keyPair.ExportPublicKeyBase64(), encryptedPrivateKey);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(privateKeyBytes);
            }
        }
        catch
        {
            keyPair.Dispose();
            throw;
        }
    }

    // Called on login: unlocks the encrypted private key vault fetched from the server.
    public static HybridKeyPair ImportEncryptedPrivateKey(string payloadBase64, string masterPassword)
    {
        var privateKeyBytes = PasswordVault.Unprotect(payloadBase64, masterPassword);
        try
        {
            return HybridKeyPair.FromPrivateKeyBytes(privateKeyBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateKeyBytes);
        }
    }

    // Called by whoever accepts a chat invite:
    // 1) Derives a classical ECDH secret.
    // 2) Generates a fresh post-quantum ML-KEM secret for the peer, and wraps a backup copy for our own future devices.
    // 3) Mixes both secrets via HKDF-SHA256 into a single 256-bit AES chat key.
    public static (byte[] SharedKey, string KeyExchangePayloadBase64) EstablishHybridChatKey(
        HybridKeyPair ownKey,
        string peerPublicKeyBase64)
    {
        var ecdhSecret = ownKey.DeriveClassicalSecret(peerPublicKeyBase64, out var peerMlKemPublic);
        var (peerCapsule, pqSecret) = PostQuantumKem.Encapsulate(peerMlKemPublic);

        // We also encapsulate for ourselves so logging in on another device later can recover the same pqSecret.
        var (selfCapsule, selfWrapKey) = ownKey.EncapsulateForSelf();

        try
        {
            var wrappedPqSecret = SymmetricCipher.Encrypt(pqSecret, selfWrapKey);
            var exchangePayload = new ChatKeyExchangePayload(
                Convert.ToBase64String(peerCapsule),
                Convert.ToBase64String(selfCapsule),
                Convert.ToBase64String(wrappedPqSecret));

            var sharedKey = CombineSecrets(ecdhSecret, pqSecret);
            return (sharedKey, Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(exchangePayload)));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(ecdhSecret);
            CryptographicOperations.ZeroMemory(pqSecret);
            CryptographicOperations.ZeroMemory(selfWrapKey);
        }
    }

    // Called when loading an existing chat or receiving a new one: reconstructs the exact same AES chat key.
    public static byte[] DeriveHybridChatKey(
        HybridKeyPair ownKey,
        Guid ownUserId,
        string peerPublicKeyBase64,
        Guid initiatorUserId,
        string keyExchangePayloadBase64)
    {
        var ecdhSecret = ownKey.DeriveClassicalSecret(peerPublicKeyBase64, out _);
        var exchange = JsonSerializer.Deserialize<ChatKeyExchangePayload>(Convert.FromBase64String(keyExchangePayloadBase64))
            ?? throw new CryptographicException("Invalid chat key exchange payload.");

        var pqSecret = ExtractPostQuantumSecret(ownKey, ownUserId, initiatorUserId, exchange);
        try
        {
            return CombineSecrets(ecdhSecret, pqSecret);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(ecdhSecret);
            CryptographicOperations.ZeroMemory(pqSecret);
        }
    }

    // Temporary ECDH-only key used for the brief moment between chat creation and ML-KEM payload arrival.
    public static byte[] DeriveEcdhFallbackKey(HybridKeyPair ownKey, string peerPublicKeyBase64) =>
        ownKey.DeriveClassicalSecret(peerPublicKeyBase64, out _);

    public static string EncryptMessage(string plaintext, byte[] sharedKey) =>
        SymmetricCipher.EncryptText(plaintext, sharedKey);

    public static string DecryptMessage(string payloadBase64, byte[] sharedKey) =>
        SymmetricCipher.DecryptText(payloadBase64, sharedKey);

    public static byte[] EncryptBytes(byte[] plaintext, byte[] sharedKey) =>
        SymmetricCipher.Encrypt(plaintext, sharedKey);

    public static byte[] DecryptBytes(byte[] combinedPayload, byte[] sharedKey) =>
        SymmetricCipher.Decrypt(combinedPayload, sharedKey);

    public static string EncryptPrivateKey(byte[] privateKeyBytes, string masterPassword) =>
        PasswordVault.Protect(privateKeyBytes, masterPassword);

    public static byte[] DecryptPrivateKey(string payloadBase64, string masterPassword) =>
        PasswordVault.Unprotect(payloadBase64, masterPassword);

    public static (string HexCode, string EmojiCode) ComputeSafetyNumber(byte[] sharedKey)
    {
        if (sharedKey is null || sharedKey.Length == 0)
        {
            return ("---- ---- ---- ----", "🔒 🔒 🔒 🔒");
        }

        var hash = SHA256.HashData(sharedKey);
        var hex = Convert.ToHexString(hash.AsSpan(0, 8));
        var hexCode = $"{hex[..4]} {hex[4..8]} {hex[8..12]} {hex[12..16]}";
        var emojiCode = string.Join(
            ' ',
            SafetyEmojis[hash[8] % SafetyEmojis.Length],
            SafetyEmojis[hash[9] % SafetyEmojis.Length],
            SafetyEmojis[hash[10] % SafetyEmojis.Length],
            SafetyEmojis[hash[11] % SafetyEmojis.Length]);

        return (hexCode, emojiCode);
    }

    public static string ComputeKeyFingerprint(string? keyBase64)
    {
        if (string.IsNullOrWhiteSpace(keyBase64))
        {
            return "—";
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(keyBase64));
        var hex = Convert.ToHexString(hash.AsSpan(0, 8));
        return $"{hex[..4]}:{hex[4..8]}:{hex[8..12]}:{hex[12..16]}";
    }

    public static (string NonceHex, string TagHex, string CiphertextBase64, int TotalBytes) InspectWirePayload(
        string? payloadBase64)
    {
        if (string.IsNullOrWhiteSpace(payloadBase64))
        {
            return ("—", "—", string.Empty, 0);
        }

        try
        {
            var raw = Convert.FromBase64String(payloadBase64);
            var nonceSize = AesGcm.NonceByteSizes.MaxSize;
            var tagSize = AesGcm.TagByteSizes.MaxSize;
            if (raw.Length < nonceSize + tagSize)
            {
                return ("—", "—", payloadBase64, raw.Length);
            }

            var nonceHex = Convert.ToHexString(raw.AsSpan(0, nonceSize));
            var tagHex = Convert.ToHexString(raw.AsSpan(nonceSize, tagSize));
            var cipherBase64 = Convert.ToBase64String(raw.AsSpan(nonceSize + tagSize));
            return (nonceHex, tagHex, cipherBase64, raw.Length);
        }
        catch (FormatException)
        {
            return ("—", "—", payloadBase64, payloadBase64.Length);
        }
    }

    private static byte[] ExtractPostQuantumSecret(
        HybridKeyPair ownKey,
        Guid ownUserId,
        Guid initiatorUserId,
        ChatKeyExchangePayload exchange)
    {
        // The peer opens PeerCapsule directly; the initiator opens SelfCapsule to unwrap their backup copy.
        if (ownUserId != initiatorUserId)
        {
            return ownKey.Decapsulate(Convert.FromBase64String(exchange.PeerCapsule));
        }

        var selfWrapKey = ownKey.Decapsulate(Convert.FromBase64String(exchange.SelfCapsule));
        try
        {
            return SymmetricCipher.Decrypt(Convert.FromBase64String(exchange.WrappedPqSecret), selfWrapKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(selfWrapKey);
        }
    }

    private static byte[] CombineSecrets(byte[] classicalSecret, byte[] postQuantumSecret)
    {
        // Both secrets are concatenated and stretched with HKDF so the final key stays strong if either algorithm breaks.
        byte[] ikm = [.. classicalSecret, .. postQuantumSecret];
        try
        {
            return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, SharedKeyBytes, salt: null, info: HybridHkdfInfo);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(ikm);
        }
    }
}
