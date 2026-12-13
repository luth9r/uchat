using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using uchat.Contracts;
using uchat_server.Domain.Invites;
using uchat_server.Features.Auth;
using uchat_server.Features.Chats;
using uchat_server.Features.Invites;
using uchat_server.Features.Messages;
using uchat_server.Features.Users;
using uchat_server.Infrastructure;
using uchat_server.Infrastructure.Persistence;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Integration;

public sealed class FullApplicationFlowTests(UchatWebApplicationFactory factory)
    : IClassFixture<UchatWebApplicationFactory>
{
    [Fact]
    public async Task InviteOnlyE2EFlow_PersistsCiphertextAndAllowsPeerDecryption()
    {
        var (aliceClient, alice, aliceEcdh, _) = await RegisterNewUserAsync("AliceParanoidPassword!2026");

        var regInviteResponse = await aliceClient.PostAsJsonAsync(
            ApiRoutes.Invites.Create,
            new CreateInviteRequest(InviteType.Registration));
        regInviteResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var regInvite = (await regInviteResponse.Content.ReadFromJsonAsync<CreateInviteResponse>())!;
        regInvite.InviteUri.ShouldStartWith("uchat://invite/register/");

        var (bobClient, bob, bobEcdh, bobPublicKeyBase64) = await RegisterNewUserAsync(
            "BobSecretPassword!2026",
            inviteCode: regInvite.Code);

        using var malloryClient = factory.CreateClient();
        var reuseAttempt = await malloryClient.PostAsJsonAsync(ApiRoutes.Auth.Register, new RegisterRequest(
            regInvite.Code,
            DeriveClientAuthHash("MalloryPass123"),
            bobPublicKeyBase64,
            bob.EncryptedPrivateKey));
        reuseAttempt.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var chatInviteResponse = await aliceClient.PostAsJsonAsync(
            ApiRoutes.Invites.Create,
            new CreateInviteRequest(InviteType.DirectChat));
        var chatInvite = (await chatInviteResponse.Content.ReadFromJsonAsync<CreateInviteResponse>())!;

        var acceptResponse = await bobClient.PostAsJsonAsync(
            ApiRoutes.Invites.Accept,
            new AcceptChatInviteRequest(chatInvite.Code));
        acceptResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var establishedChat = (await acceptResponse.Content.ReadFromJsonAsync<AcceptChatInviteResponse>())!;
        establishedChat.PeerUserId.ShouldBe(alice.UserId);
        establishedChat.PeerPublicKey.ShouldBe(alice.PublicKey);

        const string secretPlaintext = "Meet at midnight, zero-knowledge confirmed.";
        var aliceSharedKey = DeriveSharedAesKey(aliceEcdh, bobPublicKeyBase64);
        var encryptedPayload = EncryptMessage(secretPlaintext, aliceSharedKey);

        var sendResponse = await aliceClient.PostAsJsonAsync(
            ApiRoutes.Chats.Messages(establishedChat.ChatId),
            new SendMessageRequest(encryptedPayload));
        sendResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var storedMessage = await db.Messages.SingleAsync(m => m.ChatId == establishedChat.ChatId);
            storedMessage.Content.ShouldBe(encryptedPayload);
            storedMessage.Content.ShouldNotContain("midnight");
        }

        var chats = (await bobClient.GetFromJsonAsync<List<ChatDto>>(ApiRoutes.Chats.List))!;
        var bobChat = chats.ShouldHaveSingleItem();
        bobChat.ChatId.ShouldBe(establishedChat.ChatId);

        var history = (await bobClient.GetFromJsonAsync<GetChatMessagesResponse>(
            ApiRoutes.Chats.Messages(bobChat.ChatId)))!;
        history.HasMore.ShouldBeFalse();
        history.NextBeforeId.ShouldBeNull();
        history.Items.ShouldHaveSingleItem();

        var bobSharedKey = DeriveSharedAesKey(bobEcdh, establishedChat.PeerPublicKey);
        DecryptMessage(history.Items[0].Content, bobSharedKey).ShouldBe(secretPlaintext);

        aliceClient.Dispose();
        aliceEcdh.Dispose();
        bobClient.Dispose();
        bobEcdh.Dispose();
    }

    [Fact]
    public async Task PasswordRotationAndSecondDeviceLogin_EvictsOldSessionAndRecoversPrivateKey()
    {
        factory.Notifier.ClearReceivedCalls();
        const string oldPassword = "BobInitialPassword!2026";
        const string newPassword = "BobRotatedMasterPassword!999";

        var (device1Client, bob, bobEcdh, _) = await RegisterNewUserAsync(oldPassword);
        var privateKeyBytes = bobEcdh.ExportPkcs8PrivateKey();

        var oldAuthHash = DeriveClientAuthHash(oldPassword);
        var newAuthHash = DeriveClientAuthHash(newPassword);
        var reEncryptedPrivateKey = EncryptPrivateKey(privateKeyBytes, newPassword);

        var changePassResponse = await device1Client.PutAsJsonAsync(
            ApiRoutes.Users.ChangePassword,
            new ChangePasswordRequest(oldAuthHash, newAuthHash, reEncryptedPrivateKey));
        changePassResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotated = (await changePassResponse.Content.ReadFromJsonAsync<ChangePasswordResponse>())!;
        device1Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", rotated.NewSessionToken);

        using var device2Client = factory.CreateClient();
        var loginResponse = await device2Client.PostAsJsonAsync(ApiRoutes.Auth.Login, new LoginRequest(
            bob.UserId,
            newAuthHash));
        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var device2Session = (await loginResponse.Content.ReadFromJsonAsync<AuthResponse>())!;
        device2Client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", device2Session.SessionToken);

        await factory.Notifier.Received().DisconnectUserAsync(bob.UserId, Arg.Any<CancellationToken>());

        var evictedResponse = await device1Client.GetAsync(ApiRoutes.Chats.List);
        evictedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var recoveredPrivateKey = DecryptPrivateKey(device2Session.EncryptedPrivateKey, newPassword);
        recoveredPrivateKey.ShouldBe(privateKeyBytes);

        device1Client.Dispose();
        bobEcdh.Dispose();
    }

    [Fact]
    public async Task Login_WithWrongPasswordOrUnknownUser_Returns401Unauthorized()
    {
        var (client, auth, ecdh, _) = await RegisterNewUserAsync("CorrectPassword!2026");

        using var anonClient = factory.CreateClient();
        var wrongPassResponse = await anonClient.PostAsJsonAsync(
            ApiRoutes.Auth.Login,
            new LoginRequest(auth.UserId, DeriveClientAuthHash("WrongPassword!2026")));
        wrongPassResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var unknownUserResponse = await anonClient.PostAsJsonAsync(
            ApiRoutes.Auth.Login,
            new LoginRequest(Guid.NewGuid(), DeriveClientAuthHash("CorrectPassword!2026")));
        unknownUserResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        client.Dispose();
        ecdh.Dispose();
    }

    [Fact]
    public async Task ChangePassword_WithWrongCurrentPassword_Returns401Unauthorized()
    {
        const string password = "InitialPassword!2026";
        var (client, _, ecdh, _) = await RegisterNewUserAsync(password);
        var privateKeyBytes = ecdh.ExportPkcs8PrivateKey();

        var response = await client.PutAsJsonAsync(
            ApiRoutes.Users.ChangePassword,
            new ChangePasswordRequest(
                DeriveClientAuthHash("WrongCurrentPassword!2026"),
                DeriveClientAuthHash("NewPassword!2026"),
                EncryptPrivateKey(privateKeyBytes, "NewPassword!2026")));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        client.Dispose();
        ecdh.Dispose();
    }

    [Fact]
    public async Task Logout_RevokesActiveSessionToken_SubsequentRequestsReturn401()
    {
        var (client, _, ecdh, _) = await RegisterNewUserAsync("LogoutTestPassword!2026");

        var beforeLogout = await client.GetAsync(ApiRoutes.Chats.List);
        beforeLogout.StatusCode.ShouldBe(HttpStatusCode.OK);

        var logoutResponse = await client.PostAsync(ApiRoutes.Auth.Logout, content: null);
        logoutResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterLogout = await client.GetAsync(ApiRoutes.Chats.List);
        afterLogout.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        client.Dispose();
        ecdh.Dispose();
    }

    private async Task<(HttpClient Client, AuthResponse Auth, ECDiffieHellman Ecdh, string PublicKeyBase64)> RegisterNewUserAsync(
        string masterPassword,
        string? inviteCode = null)
    {
        var code = inviteCode;
        if (code is null)
        {
            using var scope = factory.Services.CreateScope();
            var inviteStore = scope.ServiceProvider.GetRequiredService<IInviteStore>();
            var now = DateTime.UtcNow;
            var invite = Invite.Create(InviteType.Registration, issuerUserId: null, now.AddHours(1), now).Value;
            inviteStore.Store(invite);
            code = invite.Code;
        }

        var client = factory.CreateClient();
        var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var publicKeyBase64 = Convert.ToBase64String(ecdh.ExportSubjectPublicKeyInfo());
        var encryptedPrivateKey = EncryptPrivateKey(ecdh.ExportPkcs8PrivateKey(), masterPassword);
        var authHash = DeriveClientAuthHash(masterPassword);

        var regResponse = await client.PostAsJsonAsync(ApiRoutes.Auth.Register, new RegisterRequest(
            code,
            authHash,
            publicKeyBase64,
            encryptedPrivateKey));
        regResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var auth = (await regResponse.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.SessionToken);
        return (client, auth, ecdh, publicKeyBase64);
    }

    private static byte[] DeriveSharedAesKey(ECDiffieHellman ownKey, string peerPublicKeyBase64)
    {
        using var peerEcdh = ECDiffieHellman.Create();
        peerEcdh.ImportSubjectPublicKeyInfo(Convert.FromBase64String(peerPublicKeyBase64), out _);
        return ownKey.DeriveKeyMaterial(peerEcdh.PublicKey);
    }

    private static string EncryptMessage(string plaintext, byte[] key) =>
        EncryptBytes(Encoding.UTF8.GetBytes(plaintext), key);

    private static string DecryptMessage(string payloadBase64, byte[] key) =>
        Encoding.UTF8.GetString(DecryptBytes(payloadBase64, key));

    private static string DeriveClientAuthHash(string masterPassword)
    {
        var salt = Encoding.UTF8.GetBytes("uchat-client-auth-v1");
        var key = Rfc2898DeriveBytes.Pbkdf2(masterPassword, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(key);
    }

    private static string EncryptPrivateKey(byte[] privateKeyBytes, string masterPassword)
    {
        var vaultSalt = RandomNumberGenerator.GetBytes(16);
        var masterKey = Rfc2898DeriveBytes.Pbkdf2(masterPassword, vaultSalt, 100_000, HashAlgorithmName.SHA256, 32);
        var encrypted = Convert.FromBase64String(EncryptBytes(privateKeyBytes, masterKey));

        var payload = new byte[vaultSalt.Length + encrypted.Length];
        Buffer.BlockCopy(vaultSalt, 0, payload, 0, vaultSalt.Length);
        Buffer.BlockCopy(encrypted, 0, payload, vaultSalt.Length, encrypted.Length);
        return Convert.ToBase64String(payload);
    }

    private static byte[] DecryptPrivateKey(string payloadBase64, string masterPassword)
    {
        var payload = Convert.FromBase64String(payloadBase64);
        var vaultSalt = payload.AsSpan(0, 16);
        var encrypted = Convert.ToBase64String(payload.AsSpan(16));

        var masterKey = Rfc2898DeriveBytes.Pbkdf2(masterPassword, vaultSalt, 100_000, HashAlgorithmName.SHA256, 32);
        return DecryptBytes(encrypted, masterKey);
    }

    private static string EncryptBytes(byte[] plaintextBytes, byte[] key)
    {
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[AesGcm.TagByteSizes.MaxSize];

        using var aes = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
        aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);

        var combined = new byte[nonce.Length + tag.Length + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(ciphertext, 0, combined, nonce.Length + tag.Length, ciphertext.Length);
        return Convert.ToBase64String(combined);
    }

    private static byte[] DecryptBytes(string combinedBase64, byte[] key)
    {
        var combined = Convert.FromBase64String(combinedBase64);
        var nonceSize = AesGcm.NonceByteSizes.MaxSize;
        var tagSize = AesGcm.TagByteSizes.MaxSize;

        var nonce = combined.AsSpan(0, nonceSize);
        var tag = combined.AsSpan(nonceSize, tagSize);
        var ciphertext = combined.AsSpan(nonceSize + tagSize);
        var plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(key, tagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        return plaintext;
    }
}
