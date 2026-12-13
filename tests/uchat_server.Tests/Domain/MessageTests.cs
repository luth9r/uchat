using Shouldly;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Domain;

public sealed class MessageTests
{
    private static readonly DateTime Now = TestFakers.DefaultUtcNow;

    [Fact]
    public void Create_WithEmptyChatId_ReturnsEmptyChatIdError()
    {
        var result = Message.Create(Guid.Empty, Guid.NewGuid(), TestFakers.MessageContent(), Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.EmptyChatId);
    }

    [Fact]
    public void Create_WithEmptySenderId_ReturnsEmptySenderIdError()
    {
        var result = Message.Create(Guid.NewGuid(), Guid.Empty, TestFakers.MessageContent(), Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.EmptySenderId);
    }

    [Fact]
    public void Create_WithValidContent_SucceedsAndRaisesDomainEvent()
    {
        var senderId = Guid.NewGuid();
        var chatId = Guid.NewGuid();
        var content = TestFakers.MessageContent();

        var result = Message.Create(chatId, senderId, $"  {content}  ", Now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Content.ShouldBe(content);
        result.Value.SentAtUtc.ShouldBe(Now);
        result.Value.DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<MessageSentDomainEvent>();
    }

    [Fact]
    public void Create_WithExactMaxLengthContent_Succeeds()
    {
        var exactMaxContent = new string('m', DomainConstraints.MessageMaxLength);

        var result = Message.Create(Guid.NewGuid(), Guid.NewGuid(), exactMaxContent, Now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Content.Length.ShouldBe(DomainConstraints.MessageMaxLength);
    }

    [Fact]
    public void Create_ExceedingMaxLength_ReturnsContentTooLongError()
    {
        var tooLongContent = new string('m', DomainConstraints.MessageMaxLength + 1);

        var result = Message.Create(Guid.NewGuid(), Guid.NewGuid(), tooLongContent, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.ContentTooLong);
    }

    [Fact]
    public void Edit_BySender_UpdatesContentAndMarksIsEdited()
    {
        var senderId = Guid.NewGuid();
        var message = TestFakers.CreateMessage(senderId: senderId);
        var updatedText = TestFakers.MessageContent();

        var result = message.Edit($"  {updatedText}  ", senderId);

        result.IsSuccess.ShouldBeTrue();
        message.Content.ShouldBe(updatedText);
        message.IsEdited.ShouldBeTrue();
    }

    [Fact]
    public void Edit_ByNonSender_ReturnsForbiddenError()
    {
        var message = TestFakers.CreateMessage();

        var result = message.Edit(TestFakers.MessageContent(), Guid.NewGuid());

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.NotAuthor);
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
    }

    [Fact]
    public void Edit_AfterDelete_ReturnsConflictError()
    {
        var senderId = Guid.NewGuid();
        var message = TestFakers.CreateMessage(senderId: senderId);
        message.Delete(senderId);

        var result = message.Edit(TestFakers.MessageContent(), senderId);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.AlreadyDeleted);
        result.Error.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public void Delete_BySender_MarksDeletedAndClearsContent()
    {
        var senderId = Guid.NewGuid();
        var message = TestFakers.CreateMessage(senderId: senderId);

        var result = message.Delete(senderId);

        result.IsSuccess.ShouldBeTrue();
        message.IsDeleted.ShouldBeTrue();
        message.Content.ShouldBeEmpty();
    }

    [Fact]
    public void Delete_WhenAlreadyDeleted_IsIdempotent()
    {
        var senderId = Guid.NewGuid();
        var message = TestFakers.CreateMessage(senderId: senderId);
        message.Delete(senderId);
        message.ClearDomainEvents();

        var secondDelete = message.Delete(senderId);

        secondDelete.IsSuccess.ShouldBeTrue();
        message.DomainEvents.ShouldBeEmpty();
    }
}
