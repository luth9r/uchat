using Shouldly;
using uchat_server.Domain.Messages;
using uchat_server.Features.Chats;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class GetChatMessagesTests : SqliteTestBase
{
    [Fact]
    public async Task Handle_PaginatesWithCursor_InChronologicalOrder()
    {
        var userId = Guid.NewGuid();
        var chat = await SeedChatAsync(userId, Guid.NewGuid());

        for (var i = 1; i <= 5; i++)
        {
            var msg = TestFakers.CreateMessage(chat.Id, userId, $"msg-{i}", FixedUtcNow.AddMinutes(i));
            Db.Messages.Add(msg);
        }
        await Db.SaveChangesAsync();

        var firstPage = await GetChatMessagesHandler.Handle(
            new GetChatMessages.Query(chat.Id, userId, Limit: 2),
            Db,
            CancellationToken.None);

        firstPage.IsSuccess.ShouldBeTrue();
        firstPage.Value.HasMore.ShouldBeTrue();
        firstPage.Value.Items.Select(m => m.Content).ShouldBe(["msg-4", "msg-5"]);
        firstPage.Value.NextBeforeId.ShouldBe(firstPage.Value.Items[0].MessageId);

        var secondPage = await GetChatMessagesHandler.Handle(
            new GetChatMessages.Query(chat.Id, userId, firstPage.Value.NextBeforeId, Limit: 2),
            Db,
            CancellationToken.None);

        secondPage.IsSuccess.ShouldBeTrue();
        secondPage.Value.HasMore.ShouldBeTrue();
        secondPage.Value.Items.Select(m => m.Content).ShouldBe(["msg-2", "msg-3"]);

        var lastPage = await GetChatMessagesHandler.Handle(
            new GetChatMessages.Query(chat.Id, userId, secondPage.Value.NextBeforeId, Limit: 2),
            Db,
            CancellationToken.None);

        lastPage.IsSuccess.ShouldBeTrue();
        lastPage.Value.HasMore.ShouldBeFalse();
        lastPage.Value.NextBeforeId.ShouldBeNull();
        lastPage.Value.Items.Select(m => m.Content).ShouldBe(["msg-1"]);
    }

    [Fact]
    public async Task Handle_WithIdenticalTimestamps_DoesNotSkipOrDuplicateMessages()
    {
        var userId = Guid.NewGuid();
        var chat = await SeedChatAsync(userId, Guid.NewGuid());
        var expectedIds = new List<Guid>();

        for (var i = 1; i <= 5; i++)
        {
            var msg = TestFakers.CreateMessage(chat.Id, userId, $"same-ts-{i}", FixedUtcNow);
            Db.Messages.Add(msg);
            expectedIds.Add(msg.Id);
        }
        await Db.SaveChangesAsync();

        var collected = new List<Guid>();
        Guid? beforeId = null;

        while (true)
        {
            var page = await GetChatMessagesHandler.Handle(
                new GetChatMessages.Query(chat.Id, userId, beforeId, Limit: 2),
                Db,
                CancellationToken.None);

            page.IsSuccess.ShouldBeTrue();
            collected.AddRange(page.Value.Items.Select(m => m.MessageId));

            if (!page.Value.HasMore)
            {
                break;
            }

            beforeId = page.Value.NextBeforeId;
        }

        collected.Count.ShouldBe(5);
        collected.Distinct().Count().ShouldBe(5);
        collected.ToHashSet().SetEquals(expectedIds).ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(GetChatMessages.MaxLimit + 1)]
    public void Validate_WithInvalidLimit_ReturnsValidationError(int invalidLimit)
    {
        var validator = new GetChatMessages.Validator();
        var result = validator.Validate(new GetChatMessages.Query(Guid.NewGuid(), Guid.NewGuid(), Limit: invalidLimit));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetChatMessages.Query.Limit));
    }

    [Fact]
    public async Task Handle_WhenUserIsNotMember_ReturnsNotChatMemberError()
    {
        var chat = await SeedChatAsync(Guid.NewGuid(), Guid.NewGuid());

        var result = await GetChatMessagesHandler.Handle(
            new GetChatMessages.Query(chat.Id, Guid.NewGuid()),
            Db,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.NotChatMember);
    }
}
