using uchat_server.Domain.Common;

namespace uchat_server.Domain.Messages;

public static class MessageReactionErrors
{
    public static readonly Error EmptyMessageId =
        Error.Validation("MessageReaction.EmptyMessageId", "Message id must not be empty.");

    public static readonly Error EmptyUserId =
        Error.Validation("MessageReaction.EmptyUserId", "User id must not be empty.");

    public static readonly Error EmptyEmoji =
        Error.Validation("MessageReaction.EmptyEmoji", "Reaction emoji must not be empty.");

    public static readonly Error EmojiTooLong =
        Error.Validation("MessageReaction.EmojiTooLong", $"Reaction emoji must not exceed {DomainConstraints.ReactionEmojiMaxLength} characters.");
}

public sealed class MessageReaction
{
    private MessageReaction()
    {
    }

    private MessageReaction(Guid messageId, Guid userId, string emoji, DateTime createdAtUtc)
    {
        MessageId = messageId;
        UserId = userId;
        Emoji = emoji;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid MessageId { get; private set; }
    public Guid UserId { get; private set; }
    public string Emoji { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<MessageReaction> Create(Guid messageId, Guid userId, string emoji, DateTime createdAtUtc)
    {
        if (messageId == Guid.Empty)
        {
            return MessageReactionErrors.EmptyMessageId;
        }

        if (userId == Guid.Empty)
        {
            return MessageReactionErrors.EmptyUserId;
        }

        Result<string> validEmoji = Ensure.Text(emoji, MessageReactionErrors.EmptyEmoji)
            .MaxLength(DomainConstraints.ReactionEmojiMaxLength, MessageReactionErrors.EmojiTooLong);
        if (validEmoji.IsFailure)
        {
            return validEmoji.Error;
        }

        return new MessageReaction(messageId, userId, validEmoji.Value, createdAtUtc);
    }
}
