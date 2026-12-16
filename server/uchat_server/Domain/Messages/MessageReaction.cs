namespace uchat_server.Domain.Messages;

public sealed class MessageReaction
{
    private MessageReaction()
    {
    }

    public MessageReaction(Guid messageId, Guid userId, string emoji, DateTime createdAtUtc)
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
}
