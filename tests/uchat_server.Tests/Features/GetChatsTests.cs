using Shouldly;
using uchat_server.Features.Chats;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class GetChatsTests : SqliteTestBase
{
    [Fact]
    public async Task Handle_ReturnsOnlyUsersChats_WithPeerPublicKeyAndLatestFirst()
    {
        var me = TestFakers.CreateUser();
        var peerOld = TestFakers.CreateUser();
        var peerNew = TestFakers.CreateUser();
        var stranger = TestFakers.CreateUser();
        Db.Users.AddRange(me, peerOld, peerNew, stranger);
        await Db.SaveChangesAsync();

        var oldChat = await SeedChatAsync(me.Id, peerOld.Id);
        var newChat = await SeedChatAsync(me.Id, peerNew.Id);
        await SeedChatAsync(peerOld.Id, stranger.Id);

        await SeedMessageAsync(oldChat.Id, me.Id, "older");
        var newerMessage = TestFakers.CreateMessage(newChat.Id, peerNew.Id, "newer", FixedUtcNow.AddMinutes(5));
        Db.Messages.Add(newerMessage);
        await Db.SaveChangesAsync();

        var result = await GetChatsHandler.Handle(new GetChats.Query(me.Id), Db, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count.ShouldBe(2);

        result.Value[0].ChatId.ShouldBe(newChat.Id);
        result.Value[0].PeerUserId.ShouldBe(peerNew.Id);
        result.Value[0].PeerPublicKey.ShouldBe(peerNew.PublicKey);
        result.Value[0].LastMessageAtUtc.ShouldBe(newerMessage.SentAtUtc);

        result.Value[1].ChatId.ShouldBe(oldChat.Id);
        result.Value[1].PeerUserId.ShouldBe(peerOld.Id);
        result.Value[1].PeerPublicKey.ShouldBe(peerOld.PublicKey);
    }

    [Fact]
    public async Task Handle_WhenChatHasNoMessages_ReturnsNullLastMessageAtUtc()
    {
        var me = TestFakers.CreateUser();
        var peer = TestFakers.CreateUser();
        Db.Users.AddRange(me, peer);
        await Db.SaveChangesAsync();

        var chat = await SeedChatAsync(me.Id, peer.Id);

        var result = await GetChatsHandler.Handle(new GetChats.Query(me.Id), Db, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var item = result.Value.ShouldHaveSingleItem();
        item.ChatId.ShouldBe(chat.Id);
        item.PeerUserId.ShouldBe(peer.Id);
        item.PeerPublicKey.ShouldBe(peer.PublicKey);
        item.LastMessageAtUtc.ShouldBeNull();
    }
}
