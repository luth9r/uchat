using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Kems;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace uchat.App.Services.Crypto;

/// <summary>
/// Thin wrapper around BouncyCastle's ML-KEM-768 (FIPS 203).
/// Think of Encapsulate as "put a fresh random secret into a box locked with someone's public key"
/// and Decapsulate as "unlock that box with the matching private key".
/// </summary>
internal static class PostQuantumKem
{
    private static readonly SecureRandom Random = new();

    public static (MLKemPublicKeyParameters Public, MLKemPrivateKeyParameters Private) GenerateKeyPair()
    {
        var generator = new MLKemKeyPairGenerator();
        generator.Init(new MLKemKeyGenerationParameters(Random, MLKemParameters.ml_kem_768));
        var pair = generator.GenerateKeyPair();
        return ((MLKemPublicKeyParameters)pair.Public, (MLKemPrivateKeyParameters)pair.Private);
    }

    public static MLKemPublicKeyParameters ImportPublicKey(byte[] encoded) =>
        MLKemPublicKeyParameters.FromEncoding(MLKemParameters.ml_kem_768, encoded);

    public static MLKemPrivateKeyParameters ImportPrivateKey(byte[] encoded) =>
        MLKemPrivateKeyParameters.FromEncoding(MLKemParameters.ml_kem_768, encoded);

    public static (byte[] Capsule, byte[] Secret) Encapsulate(MLKemPublicKeyParameters publicKey)
    {
        var encapsulator = new MLKemEncapsulator(MLKemParameters.ml_kem_768);
        encapsulator.Init(new ParametersWithRandom(publicKey, Random));

        var capsule = new byte[encapsulator.EncapsulationLength];
        var secret = new byte[encapsulator.SecretLength];
        encapsulator.Encapsulate(capsule, 0, capsule.Length, secret, 0, secret.Length);
        return (capsule, secret);
    }

    public static byte[] Decapsulate(MLKemPrivateKeyParameters privateKey, byte[] capsule)
    {
        var decapsulator = new MLKemDecapsulator(MLKemParameters.ml_kem_768);
        decapsulator.Init(privateKey);

        var secret = new byte[decapsulator.SecretLength];
        decapsulator.Decapsulate(capsule, 0, capsule.Length, secret, 0, secret.Length);
        return secret;
    }
}
