using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using uchat.Contracts;
using uchat_server.Domain.Chats;
using uchat_server.Features.Chats;
using uchat_server.Infrastructure.Networking;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class SetChatKeyExchangeTests : SqliteTestBase
{
    [Fact]
    public async Task Handle_ValidMemberAndEmptyPayload_StoresKeyExchangeAndNotifies()
    {
        var userA = TestFakers.CreateUser();
        var userB = TestFakers.CreateUser();
        var chat = Chat.Create(userA.Id, userB.Id).Value;
        Db.Users.AddRange(userA, userB);
        Db.Chats.Add(chat);
        await Db.SaveChangesAsync();

        const int hybridPqPayloadLength = 3000;
        var notifier = Substitute.For<IPushNotifier>();
        var payload = new string('K', hybridPqPayloadLength);
        var result = await SetChatKeyExchangeHandler.Handle(
            new SetChatKeyExchange.Command(chat.Id, userB.Id, payload),
            Db,
            notifier,
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var saved = await Db.Chats.AsNoTracking().SingleAsync(c => c.Id == chat.Id);
        saved.KeyExchangeInitiatorUserId.ShouldBe(userB.Id);
        saved.KeyExchangePayload.ShouldBe(payload);
        await notifier.Received(1).NotifyChatAsync(
            chat.Id,
            ChatEventTypes.ChatKeyUpdated,
            Arg.Any<object>(),
            CancellationToken.None);
    }

    [Fact]
    public async Task Handle_NonMember_ReturnsForbidden()
    {
        var userA = TestFakers.CreateUser();
        var userB = TestFakers.CreateUser();
        var outsider = TestFakers.CreateUser();
        var chat = Chat.Create(userA.Id, userB.Id).Value;
        Db.Users.AddRange(userA, userB, outsider);
        Db.Chats.Add(chat);
        await Db.SaveChangesAsync();

        var notifier = Substitute.For<IPushNotifier>();
        var result = await SetChatKeyExchangeHandler.Handle(
            new SetChatKeyExchange.Command(chat.Id, outsider.Id, "payload"),
            Db,
            notifier,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(ChatErrors.NotMember);
    }

    [Fact]
    public async Task Handle_AlreadySet_ReturnsConflict()
    {
        var userA = TestFakers.CreateUser();
        var userB = TestFakers.CreateUser();
        var chat = Chat.Create(userA.Id, userB.Id).Value;
        chat.SetKeyExchange(userB.Id, "initial-payload").IsSuccess.ShouldBeTrue();
        Db.Users.AddRange(userA, userB);
        Db.Chats.Add(chat);
        await Db.SaveChangesAsync();

        var notifier = Substitute.For<IPushNotifier>();
        var result = await SetChatKeyExchangeHandler.Handle(
            new SetChatKeyExchange.Command(chat.Id, userA.Id, "overwrite-payload"),
            Db,
            notifier,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(ChatErrors.KeyExchangeAlreadySet);
    }
}
