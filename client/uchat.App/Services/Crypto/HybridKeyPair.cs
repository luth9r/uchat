using System.Security.Cryptography;
using System.Text.Json;
using Org.BouncyCastle.Crypto.Parameters;
using uchat.App.Services.Crypto;

namespace uchat.App.Services;

/// <summary>
/// Holds a user's hybrid identity: a classical ECDH (P-256) key pair + a post-quantum ML-KEM-768 key pair.
/// Created only via <see cref="E2ECryptoService.CreateAccountKeys"/> or <see cref="E2ECryptoService.ImportEncryptedPrivateKey"/>
/// so callers never have to manage raw crypto types directly.
/// </summary>
public sealed class HybridKeyPair : IDisposable
{
    internal sealed record SerializedKeys(string Ecdh, string MlKem, int Version = 1);

    private readonly ECDiffieHellman _ecdh;
    private readonly MLKemPublicKeyParameters _mlKemPublic;
    private readonly MLKemPrivateKeyParameters _mlKemPrivate;

    private HybridKeyPair(
        ECDiffieHellman ecdh,
        MLKemPublicKeyParameters mlKemPublic,
        MLKemPrivateKeyParameters mlKemPrivate)
    {
        _ecdh = ecdh;
        _mlKemPublic = mlKemPublic;
        _mlKemPrivate = mlKemPrivate;
    }

    // Packages both public keys into a Base64-encoded JSON blob safe to store on the server.
    public string ExportPublicKeyBase64()
    {
        var payload = new SerializedKeys(
            Convert.ToBase64String(_ecdh.ExportSubjectPublicKeyInfo()),
            Convert.ToBase64String(_mlKemPublic.GetEncoded()));
        return Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(payload));
    }

    // Serializes both private keys so they can be encrypted with the user's master password.
    public byte[] ExportPrivateKeyBytes()
    {
        var ecdhPrivate = _ecdh.ExportPkcs8PrivateKey();
        var mlKemPrivate = _mlKemPrivate.GetEncoded();
        try
        {
            var payload = new SerializedKeys(
                Convert.ToBase64String(ecdhPrivate),
                Convert.ToBase64String(mlKemPrivate));
            return JsonSerializer.SerializeToUtf8Bytes(payload);
        }
        finally
        {
            // Wipe raw key material from memory as soon as it's serialized.
            CryptographicOperations.ZeroMemory(ecdhPrivate);
            CryptographicOperations.ZeroMemory(mlKemPrivate);
        }
    }

    internal static HybridKeyPair Generate()
    {
        var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        try
        {
            var (mlKemPub, mlKemPriv) = PostQuantumKem.GenerateKeyPair();
            return new HybridKeyPair(ecdh, mlKemPub, mlKemPriv);
        }
        catch
        {
            ecdh.Dispose();
            throw;
        }
    }

    internal static HybridKeyPair FromPrivateKeyBytes(byte[] privateKeyBytes)
    {
        var ecdh = ECDiffieHellman.Create();
        try
        {
            var keys = JsonSerializer.Deserialize<SerializedKeys>(privateKeyBytes)
                ?? throw new CryptographicException("Invalid hybrid private key format.");

            ecdh.ImportPkcs8PrivateKey(Convert.FromBase64String(keys.Ecdh), out _);
            var mlKemPriv = PostQuantumKem.ImportPrivateKey(Convert.FromBase64String(keys.MlKem));
            return new HybridKeyPair(ecdh, mlKemPriv.GetPublicKey(), mlKemPriv);
        }
        catch
        {
            ecdh.Dispose();
            throw;
        }
    }

    // Computes the classical ECDH shared secret and also extracts the peer's ML-KEM public key.
    internal byte[] DeriveClassicalSecret(string peerPublicKeyBase64, out MLKemPublicKeyParameters peerMlKemPublic)
    {
        var keys = JsonSerializer.Deserialize<SerializedKeys>(Convert.FromBase64String(peerPublicKeyBase64))
            ?? throw new CryptographicException("Invalid hybrid public key format.");

        using var peerEcdh = ECDiffieHellman.Create();
        peerEcdh.ImportSubjectPublicKeyInfo(Convert.FromBase64String(keys.Ecdh), out _);
        peerMlKemPublic = PostQuantumKem.ImportPublicKey(Convert.FromBase64String(keys.MlKem));

        return _ecdh.DeriveKeyMaterial(peerEcdh.PublicKey);
    }

    internal (byte[] Capsule, byte[] Secret) EncapsulateForSelf() =>
        PostQuantumKem.Encapsulate(_mlKemPublic);

    internal byte[] Decapsulate(byte[] capsule) =>
        PostQuantumKem.Decapsulate(_mlKemPrivate, capsule);

    public void Dispose() => _ecdh.Dispose();
}
