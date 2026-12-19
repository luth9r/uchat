namespace uchat.Contracts;

public enum InviteType
{
    Registration = 0,
    DirectChat = 1,
}

public static class ChatEventTypes
{
    public const string ChatCreated = "chat.created";
    public const string ChatKeyUpdated = "chat.key_updated";
    public const string MessageSent = "message.sent";
    public const string MessageEdited = "message.edited";
    public const string MessageDeleted = "message.deleted";
    public const string MessageReactionUpdated = "message.reaction_updated";
    public const string SessionRevoked = "session.revoked";
}
