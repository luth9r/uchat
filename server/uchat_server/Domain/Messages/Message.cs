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
        Guid? attachmentId = null)
    {
        if (chatId == Guid.Empty)
        {
            return MessageErrors.EmptyChatId;
        }

        if (senderId == Guid.Empty)
        {
            return MessageErrors.EmptySenderId;
        }

        if (attachmentId.HasValue && attachmentId.Value == Guid.Empty)
        {
            return MessageErrors.InvalidAttachment;
        }

        var validContent = ValidateContent(content);
        if (validContent.IsFailure)
        {
            return validContent.Error;
        }

        return new Message(chatId, senderId, validContent.Value, sentAtUtc, attachmentId);
    }

    public Result Edit(string newContent, Guid actorUserId)
    {
        if (!IsSentBy(actorUserId))
        {
            return MessageErrors.NotAuthor;
        }

        if (IsDeleted)
        {
            return MessageErrors.AlreadyDeleted;
        }

        var validContent = ValidateContent(newContent);
        if (validContent.IsFailure)
        {
            return validContent.Error;
        }

        Content = validContent.Value;
        IsEdited = true;
        RaiseDomainEvent(new MessageEditedDomainEvent(Id, ChatId));
        return Result.Success();
    }

    public Result Delete(Guid actorUserId)
    {
        if (!IsSentBy(actorUserId))
        {
            return MessageErrors.NotAuthor;
        }

        if (IsDeleted)
        {
            return Result.Success();
        }

        IsDeleted = true;
        Content = string.Empty;
        AttachmentId = null;
        RaiseDomainEvent(new MessageDeletedDomainEvent(Id, ChatId));
        return Result.Success();
    }

    public void RecordReactionUpdated()
    {
        if (!IsDeleted)
        {
            RaiseDomainEvent(new MessageReactionUpdatedDomainEvent(Id, ChatId));
        }
    }

    private bool IsSentBy(Guid userId) => SenderId == userId;

    private static Result<string> ValidateContent(string content) =>
        Ensure.Text(content, MessageErrors.EmptyContent)
            .MaxLength(DomainConstraints.MessageMaxLength, MessageErrors.ContentTooLong);
}
