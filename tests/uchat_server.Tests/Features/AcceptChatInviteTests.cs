using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;
using Shouldly;
using uchat.Contracts;
using uchat_server.Domain.Chats;
using uchat_server.Domain.Invites;
using uchat_server.Features.Invites;
using uchat_server.Infrastructure.Networking;
using uchat_server.Infrastructure.Persistence;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class AcceptChatInviteTests : SqliteTestBase
{
    [Fact]
    public async Task Handle_WhenDirectChatAlreadyExists_ReturnsAlreadyExistsWithoutCreatingDuplicate()
    {
        var issuer = TestFakers.CreateUser();
        var consumer = TestFakers.CreateUser();
        Db.Users.AddRange(issuer, consumer);
        await Db.SaveChangesAsync();

        await SeedChatAsync(issuer.Id, consumer.Id);

        var now = DateTime.UtcNow;
        TimeProvider.GetUtcNow().Returns(new DateTimeOffset(now));

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var inviteStore = new MemoryCacheInviteStore(memoryCache);
        var invite = TestFakers.CreateInvite(
            type: InviteType.DirectChat,
            issuerUserId: issuer.Id,
            expiresAtUtc: now.AddHours(1),
            utcNow: now);
        inviteStore.Store(invite);

        var notifier = Substitute.For<IPushNotifier>();

        var result = await AcceptChatInviteHandler.Handle(
            new AcceptChatInvite.Command(consumer.Id, invite.Code),
            Db,
            inviteStore,
            notifier,
            TimeProvider,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(ChatErrors.AlreadyExists);
        (await Db.Chats.CountAsync()).ShouldBe(1);
    }
}
