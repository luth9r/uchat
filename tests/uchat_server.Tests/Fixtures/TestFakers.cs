using Bogus;
using uchat.Contracts;
using uchat_server.Domain.Chats;
using uchat_server.Domain.Invites;
using uchat_server.Domain.Messages;
using uchat_server.Domain.Users;

namespace uchat_server.Tests.Fixtures;

public static class TestFakers
{
    private static readonly Faker Faker = new() { Random = new Randomizer(20261128) };

    public static readonly DateTime DefaultUtcNow = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    public static string PasswordHash() => Faker.Random.Hash(64);

    public static string PublicKey() => Convert.ToBase64String(Faker.Random.Bytes(32));

    public static string EncryptedPrivateKey() => Convert.ToBase64String(Faker.Random.Bytes(64));

    public static string SessionToken() => Faker.Random.AlphaNumeric(32);

    public static string InviteCode() => Faker.Random.AlphaNumeric(16);

    public static string MessageContent() => Faker.Lorem.Sentence();

    public static User CreateUser(
        string? passwordHash = null,
        string? publicKey = null,
        string? encryptedPrivateKey = null) =>
        User.Create(
            passwordHash ?? PasswordHash(),
            publicKey ?? PublicKey(),
            encryptedPrivateKey ?? EncryptedPrivateKey()).Value;

    public static Invite CreateInvite(
        string? code = null,
        InviteType type = InviteType.Registration,
        Guid? issuerUserId = null,
        DateTime? expiresAtUtc = null,
        DateTime? utcNow = null)
    {
        var now = utcNow ?? DefaultUtcNow;
        var issuer = issuerUserId ?? (type == InviteType.DirectChat ? Guid.NewGuid() : null);

        return Invite.Create(
            code ?? InviteCode(),
            type,
            issuer,
            expiresAtUtc ?? now.AddHours(24),
            now).Value;
    }

    public static Chat CreateChat(Guid? firstUserId = null, Guid? secondUserId = null) =>
        Chat.Create(
            firstUserId ?? Guid.NewGuid(),
            secondUserId ?? Guid.NewGuid()).Value;

    public static Message CreateMessage(
        Guid? chatId = null,
        Guid? senderId = null,
        string? content = null,
        DateTime? utcNow = null) =>
        Message.Create(
            chatId ?? Guid.NewGuid(),
            senderId ?? Guid.NewGuid(),
            content ?? MessageContent(),
            utcNow ?? DefaultUtcNow).Value;
}
