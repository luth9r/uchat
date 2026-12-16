using Shouldly;
using uchat_server.Features.Chats;
using uchat_server.Features.Messages;
using uchat_server.Infrastructure.Daemon;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class ToggleReactionTests : SqliteTestBase
{
    [Fact]
    public async Task Handle_TogglesReactionOnAndOff_AndAppearsInHistory()
    {
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var chat = await SeedChatAsync(aliceId, bobId);
        var message = await SeedMessageAsync(chatId: chat.Id, senderId: aliceId);

        // Alice adds 👍
        var r1 = await ToggleReactionHandler.Handle(
            new ToggleReaction.Command(message.Id, aliceId, "👍"),
            Db,
            TimeProvider.System,
            CancellationToken.None);

        r1.IsSuccess.ShouldBeTrue();
        r1.Value!.Reactions.Count.ShouldBe(1);
        r1.Value.Reactions[0].Emoji.ShouldBe("👍");
        r1.Value.Reactions[0].Count.ShouldBe(1);
        r1.Value.Reactions[0].ReactedByCurrentUser.ShouldBeTrue();

        // Bob also adds 👍
        var r2 = await ToggleReactionHandler.Handle(
            new ToggleReaction.Command(message.Id, bobId, "👍"),
            Db,
            TimeProvider.System,
            CancellationToken.None);

        r2.IsSuccess.ShouldBeTrue();
        r2.Value!.Reactions[0].Count.ShouldBe(2);
        r2.Value.Reactions[0].ReactedByCurrentUser.ShouldBeTrue();

        // History shows count = 2
        var history = await GetChatMessagesHandler.Handle(
            new GetChatMessages.Query(chat.Id, aliceId),
            Db,
            CancellationToken.None);

        history.IsSuccess.ShouldBeTrue();
        history.Value!.Items.Count.ShouldBe(1);
        history.Value.Items[0].Reactions.ShouldNotBeNull();
        history.Value.Items[0].Reactions![0].Emoji.ShouldBe("👍");
        history.Value.Items[0].Reactions![0].Count.ShouldBe(2);
        history.Value.Items[0].Reactions![0].ReactedByCurrentUser.ShouldBeTrue();

        // Alice toggles 👍 off
        var r3 = await ToggleReactionHandler.Handle(
            new ToggleReaction.Command(message.Id, aliceId, "👍"),
            Db,
            TimeProvider.System,
            CancellationToken.None);

        r3.IsSuccess.ShouldBeTrue();
        r3.Value!.Reactions.Count.ShouldBe(1);
        r3.Value.Reactions[0].Count.ShouldBe(1);
        r3.Value.Reactions[0].ReactedByCurrentUser.ShouldBeFalse();
    }

    [Fact]
    public async Task Handle_MoreThanThreeDistinctReactions_ReturnsValidationError()
    {
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var chat = await SeedChatAsync(aliceId, bobId);
        var message = await SeedMessageAsync(chatId: chat.Id, senderId: aliceId);

        (await ToggleReactionHandler.Handle(new ToggleReaction.Command(message.Id, aliceId, "👍"), Db, TimeProvider.System, CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await ToggleReactionHandler.Handle(new ToggleReaction.Command(message.Id, aliceId, "❤️"), Db, TimeProvider.System, CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await ToggleReactionHandler.Handle(new ToggleReaction.Command(message.Id, aliceId, "😂"), Db, TimeProvider.System, CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var fourth = await ToggleReactionHandler.Handle(
            new ToggleReaction.Command(message.Id, bobId, "🔥"),
            Db,
            TimeProvider.System,
            CancellationToken.None);

        fourth.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void DaemonLauncher_DefaultRun_RunsInCurrentProcess()
    {
        DaemonLauncher.TryParsePort(["8100"], out var port).ShouldBeTrue();
        port.ShouldBe(8100);

        DaemonLauncher.ShouldRunHost(["8100"], 8100).ShouldBeTrue();
        DaemonLauncher.ShouldRunHost(["8100", "--daemonized"], 8100).ShouldBeTrue();
    }
}
