using System.Security.Cryptography;
using Shouldly;
using uchat.App.Services;

namespace uchat.App.Tests;

public sealed class E2ECryptoServiceTests
{
    private const int Sha256KeyBytes = 32;
    private const int VaultSaltBytes = 16;
    private const int AesGcmMinimumFrameBytes = 28; // 12-byte nonce + 16-byte tag

    [Fact]
    public void DeriveClientAuthHash_SamePassword_ReturnsDeterministic32ByteBase64Hash()
    {
        var first = E2ECryptoService.DeriveClientAuthHash("MySecretPassword!1");
        var second = E2ECryptoService.DeriveClientAuthHash("MySecretPassword!1");

        first.ShouldBe(second, "Identical master passwords should produce identical client auth hashes.");
        Convert.FromBase64String(first).Length.ShouldBe(Sha256KeyBytes, "Client auth hash should decode to 32 bytes.");
    }

    [Fact]
    public void DeriveClientAuthHash_DifferentPasswords_ReturnsDistinctHashes()
    {
        var first = E2ECryptoService.DeriveClientAuthHash("PasswordOne!1");
        var second = E2ECryptoService.DeriveClientAuthHash("PasswordTwo!2");

        first.ShouldNotBe(second);
    }

    [Fact]
    public void DeriveClientAuthHash_NullPassword_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => E2ECryptoService.DeriveClientAuthHash(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void DeriveClientAuthHash_WhitespacePassword_ThrowsArgumentException(string password)
    {
        Should.Throw<ArgumentException>(() => E2ECryptoService.DeriveClientAuthHash(password));
    }

    [Fact]
    public void CreateAccountKeys_AndImportEncryptedPrivateKey_RoundTripsMatchingPublicKey()
    {
        var (aliceKey, alicePublicKey, encryptedPrivateKey) = E2ECryptoService.CreateAccountKeys("AlicePass!2026");
        using (aliceKey)
        {
            using var imported = E2ECryptoService.ImportEncryptedPrivateKey(encryptedPrivateKey, "AlicePass!2026");
            imported.ExportPublicKeyBase64().ShouldBe(alicePublicKey);
        }
    }

    [Fact]
    public void CreateAccountKeys_SamePasswordTwice_ProducesDistinctEncryptedPayloads()
    {
        var (firstKey, firstPub, firstEncrypted) = E2ECryptoService.CreateAccountKeys("SamePassword!1");
        var (secondKey, secondPub, secondEncrypted) = E2ECryptoService.CreateAccountKeys("SamePassword!1");
        using (firstKey)
        using (secondKey)
        {
            firstPub.ShouldNotBe(secondPub, "Each account should receive a freshly generated key pair.");
            firstEncrypted.ShouldNotBe(secondEncrypted, "Random salt and nonce should produce distinct encrypted vaults.");
        }
    }

    [Fact]
    public void ImportEncryptedPrivateKey_WithWrongPassword_ThrowsCryptographicException()
    {
        var (aliceKey, _, encryptedPrivateKey) = E2ECryptoService.CreateAccountKeys("CorrectPassword!");
        using (aliceKey)
        {
            Should.Throw<CryptographicException>(() =>
                E2ECryptoService.ImportEncryptedPrivateKey(encryptedPrivateKey, "WrongPassword!"));
        }
    }

    [Fact]
    public void DecryptPrivateKey_PayloadAtSaltLengthBoundary_ThrowsCryptographicException()
    {
        var saltOnlyPayload = Convert.ToBase64String(new byte[VaultSaltBytes]);

        Should.Throw<CryptographicException>(() =>
            E2ECryptoService.DecryptPrivateKey(saltOnlyPayload, "AnyPassword!1"));
    }

    [Fact]
    public void EstablishAndDeriveHybridChatKey_BetweenTwoPeersAndNewDevice_IsSymmetricAnd32Bytes()
    {
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var (aliceKey, alicePub, aliceEncryptedPriv) = E2ECryptoService.CreateAccountKeys("AlicePass!");
        var (bobKey, bobPub, bobEncryptedPriv) = E2ECryptoService.CreateAccountKeys("BobPass!");
        using (aliceKey)
        using (bobKey)
        {
            var (bobShared, kemPayload) = E2ECryptoService.EstablishHybridChatKey(bobKey, alicePub);
            var aliceShared = E2ECryptoService.DeriveHybridChatKey(aliceKey, aliceId, bobPub, bobId, kemPayload);

            using var bobSecondDevice = E2ECryptoService.ImportEncryptedPrivateKey(bobEncryptedPriv, "BobPass!");
            var bobSecondDeviceShared = E2ECryptoService.DeriveHybridChatKey(bobSecondDevice, bobId, alicePub, bobId, kemPayload);

            using var aliceSecondDevice = E2ECryptoService.ImportEncryptedPrivateKey(aliceEncryptedPriv, "AlicePass!");
            var aliceSecondDeviceShared = E2ECryptoService.DeriveHybridChatKey(aliceSecondDevice, aliceId, bobPub, bobId, kemPayload);

            bobShared.Length.ShouldBe(Sha256KeyBytes, "Derived hybrid shared key should be 32 bytes.");
            aliceShared.ShouldBe(bobShared, "Both peers should derive the identical hybrid shared secret.");
            bobSecondDeviceShared.ShouldBe(bobShared, "Initiator logging in from a new device should recover the same hybrid key.");
            aliceSecondDeviceShared.ShouldBe(bobShared, "Peer logging in from a new device should recover the same hybrid key.");
        }
    }

    [Fact]
    public void DeriveEcdhFallbackKey_BetweenTwoPeers_IsSymmetric32BytesAndDistinctFromThirdParty()
    {
        var (aliceKey, alicePub, _) = E2ECryptoService.CreateAccountKeys("AlicePass!");
        var (bobKey, bobPub, _) = E2ECryptoService.CreateAccountKeys("BobPass!");
        var (eveKey, _, _) = E2ECryptoService.CreateAccountKeys("EvePass!");
        using (aliceKey)
        using (bobKey)
        using (eveKey)
        {
            var aliceShared = E2ECryptoService.DeriveEcdhFallbackKey(aliceKey, bobPub);
            var bobShared = E2ECryptoService.DeriveEcdhFallbackKey(bobKey, alicePub);
            var eveShared = E2ECryptoService.DeriveEcdhFallbackKey(eveKey, bobPub);

            aliceShared.Length.ShouldBe(Sha256KeyBytes, "ECDH fallback key should be 32 bytes.");
            aliceShared.ShouldBe(bobShared, "Both peers should derive the identical ECDH fallback key.");
            eveShared.ShouldNotBe(aliceShared, "Third party must not derive the same ECDH fallback key.");
        }
    }

    [Fact]
    public void DeriveHybridChatKey_WithMalformedPayload_Throws()
    {
        var (aliceKey, _, _) = E2ECryptoService.CreateAccountKeys("AlicePass!");
        var (bobKey, bobPub, _) = E2ECryptoService.CreateAccountKeys("BobPass!");
        using (aliceKey)
        using (bobKey)
        {
            var malformedBase64 = Convert.ToBase64String("{\"V\":1}"u8.ToArray());

            Should.Throw<Exception>(() =>
                E2ECryptoService.DeriveHybridChatKey(aliceKey, Guid.NewGuid(), bobPub, Guid.NewGuid(), malformedBase64));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("Zero-knowledge hello!")]
    [InlineData("Привет 🔐\nLine 2")]
    public void EncryptAndDecryptMessage_ValidPlaintext_RoundTripsExactly(string plaintext)
    {
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var (aliceKey, alicePub, _) = E2ECryptoService.CreateAccountKeys("AlicePass!");
        var (bobKey, bobPub, _) = E2ECryptoService.CreateAccountKeys("BobPass!");
        using (aliceKey)
        using (bobKey)
        {
            var (bobShared, kemPayload) = E2ECryptoService.EstablishHybridChatKey(bobKey, alicePub);
            var aliceShared = E2ECryptoService.DeriveHybridChatKey(aliceKey, aliceId, bobPub, bobId, kemPayload);

            var ciphertext = E2ECryptoService.EncryptMessage(plaintext, aliceShared);
            var decrypted = E2ECryptoService.DecryptMessage(ciphertext, bobShared);

            decrypted.ShouldBe(plaintext);
        }
    }

    [Fact]
    public void EncryptMessage_SamePlaintextTwice_ProducesDistinctCiphertextsWithoutPlaintextLeak()
    {
        var (aliceKey, alicePub, _) = E2ECryptoService.CreateAccountKeys("AlicePass!");
        var (bobKey, _, _) = E2ECryptoService.CreateAccountKeys("BobPass!");
        using (aliceKey)
        using (bobKey)
        {
            var (sharedKey, _) = E2ECryptoService.EstablishHybridChatKey(bobKey, alicePub);

            var first = E2ECryptoService.EncryptMessage("Zero-knowledge hello!", sharedKey);
            var second = E2ECryptoService.EncryptMessage("Zero-knowledge hello!", sharedKey);

            first.ShouldNotBe(second, "Random nonces should prevent identical plaintexts from producing equal ciphertexts.");
            first.ShouldNotContain("hello", Case.Insensitive, "Ciphertext should not leak plaintext content.");
        }
    }

    [Fact]
    public void DecryptMessage_WithTamperedCiphertext_ThrowsAuthenticationTagMismatchException()
    {
        var (aliceKey, alicePub, _) = E2ECryptoService.CreateAccountKeys("AlicePass!");
        var (bobKey, _, _) = E2ECryptoService.CreateAccountKeys("BobPass!");
        using (aliceKey)
        using (bobKey)
        {
            var (sharedKey, _) = E2ECryptoService.EstablishHybridChatKey(bobKey, alicePub);
            var raw = Convert.FromBase64String(E2ECryptoService.EncryptMessage("Authentic message", sharedKey));
            raw[^1] ^= 0xFF;
            var tampered = Convert.ToBase64String(raw);

            Should.Throw<AuthenticationTagMismatchException>(() =>
                E2ECryptoService.DecryptMessage(tampered, sharedKey));
        }
    }

    [Fact]
    public void DecryptMessage_WithWrongSharedKey_ThrowsAuthenticationTagMismatchException()
    {
        var (aliceKey, alicePub, _) = E2ECryptoService.CreateAccountKeys("AlicePass!");
        var (bobKey, _, _) = E2ECryptoService.CreateAccountKeys("BobPass!");
        var (malloryKey, malloryPub, _) = E2ECryptoService.CreateAccountKeys("MalloryPass!");
        using (aliceKey)
        using (bobKey)
        using (malloryKey)
        {
            var (aliceBobShared, _) = E2ECryptoService.EstablishHybridChatKey(bobKey, alicePub);
            var (wrongShared, _) = E2ECryptoService.EstablishHybridChatKey(malloryKey, malloryPub);
            var ciphertext = E2ECryptoService.EncryptMessage("Confidential", aliceBobShared);

            Should.Throw<AuthenticationTagMismatchException>(() =>
                E2ECryptoService.DecryptMessage(ciphertext, wrongShared));
        }
    }

    [Fact]
    public void DecryptMessage_WithTruncatedPayloadBelowNonceAndTagSize_ThrowsCryptographicException()
    {
        var truncatedPayload = Convert.ToBase64String(new byte[AesGcmMinimumFrameBytes - 1]);
        var sharedKey = new byte[Sha256KeyBytes];

        Should.Throw<CryptographicException>(() =>
            E2ECryptoService.DecryptMessage(truncatedPayload, sharedKey));
    }
}
