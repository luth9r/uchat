using uchat_server.Domain.Common;

namespace uchat_server.Domain.Messages;

public static class MessageErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Message.NotFound", "Message was not found.");

    public static readonly Error EmptyContent =
        Error.Validation("Message.EmptyContent", "Message content must not be empty.");

    public static readonly Error ContentTooLong =
        Error.Validation("Message.ContentTooLong", $"Message content must not exceed {DomainConstraints.MessageMaxLength} characters.");

    public static readonly Error NotAuthor =
        Error.Forbidden("Message.NotAuthor", "Only the sender can modify this message.");

    public static readonly Error AlreadyDeleted =
        Error.Conflict("Message.AlreadyDeleted", "Cannot edit a deleted message.");

    public static readonly Error NotChatMember =
        Error.Forbidden("Message.NotChatMember", "Sender is not a member of this chat.");

    public static readonly Error EmptyChatId =
        Error.Validation("Message.EmptyChatId", "Chat id must not be empty.");

    public static readonly Error EmptySenderId =
        Error.Validation("Message.EmptySenderId", "Sender id must not be empty.");

    public static readonly Error InvalidAttachment =
        Error.Validation("Message.InvalidAttachment", "Attachment does not exist or does not belong to this chat.");
}

public sealed class Message : Entity
{
    private Message()
    {
    }

    private Message(Guid chatId, Guid senderId, string content, DateTime sentAtUtc, Guid? attachmentId = null)
    {
        Id = Guid.CreateVersion7(new DateTimeOffset(DateTime.SpecifyKind(sentAtUtc, DateTimeKind.Utc)));
        ChatId = chatId;
        SenderId = senderId;
        Content = content;
        SentAtUtc = sentAtUtc;
        AttachmentId = attachmentId;
        RaiseDomainEvent(new MessageSentDomainEvent(Id, ChatId, SenderId, SentAtUtc));
    }

    public Guid ChatId { get; private set; }
    public Guid SenderId { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public DateTime SentAtUtc { get; private set; }
    public bool IsEdited { get; private set; }
    public bool IsDeleted { get; private set; }
    public Guid? AttachmentId { get; private set; }

    public static Result<Message> Create(
        Guid chatId,
        Guid senderId,
        string content,
        DateTime sentAtUtc,
        Guid? attachmentId = null) =>
        throw new NotImplementedException();

    public Result Edit(string newContent, Guid actorUserId) =>
        throw new NotImplementedException();

    public Result Delete(Guid actorUserId) =>
        throw new NotImplementedException();

    public void RecordReactionUpdated() =>
        throw new NotImplementedException();
}
