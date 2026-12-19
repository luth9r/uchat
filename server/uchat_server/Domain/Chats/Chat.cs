using uchat_server.Domain.Common;

namespace uchat_server.Domain.Chats;

public static class ChatErrors
{
    public static readonly Error EmptyParticipant =
        Error.Validation("Chat.EmptyParticipant", "Participant id must not be empty.");

    public static readonly Error SameUser =
        Error.Validation("Chat.SameUser", "Direct chat requires two distinct users.");

    public static readonly Error NotFound =
        Error.NotFound("Chat.NotFound", "Chat was not found.");

    public static readonly Error AlreadyExists =
        Error.Conflict("Chat.AlreadyExists", "A direct chat between these users already exists.");

    public static readonly Error NotMember =
        Error.Forbidden("Chat.NotMember", "User is not a member of this chat.");

    public static readonly Error EmptyKeyExchangePayload =
        Error.Validation("Chat.EmptyKeyExchangePayload", "Key exchange payload must not be empty.");

    public static readonly Error KeyExchangePayloadTooLong =
        Error.Validation("Chat.KeyExchangePayloadTooLong", $"Key exchange payload must not exceed {DomainConstraints.KeyExchangePayloadMaxLength} characters.");

    public static readonly Error KeyExchangeAlreadySet =
        Error.Conflict("Chat.KeyExchangeAlreadySet", "Key exchange payload has already been established for this chat.");
}

public sealed class Chat : Entity
{
    private readonly List<ChatMember> _members = [];

    private Chat()
    {
    }

    public IReadOnlyCollection<ChatMember> Members => _members.AsReadOnly();
    public Guid? KeyExchangeInitiatorUserId { get; private set; }
    public string? KeyExchangePayload { get; private set; }

    public static Result<Chat> Create(Guid firstUserId, Guid secondUserId)
    {
        if (firstUserId == Guid.Empty || secondUserId == Guid.Empty)
        {
            return ChatErrors.EmptyParticipant;
        }

        if (firstUserId == secondUserId)
        {
            return ChatErrors.SameUser;
        }

        var chat = new Chat();
        chat.AddMember(firstUserId);
        chat.AddMember(secondUserId);
        return chat;
    }

    public bool HasMember(Guid userId) => _members.Any(member => member.UserId == userId);

    public Result SetKeyExchange(Guid actorUserId, string keyExchangePayload)
    {
        if (!HasMember(actorUserId))
        {
            return ChatErrors.NotMember;
        }

        if (KeyExchangePayload is not null)
        {
            return ChatErrors.KeyExchangeAlreadySet;
        }

        Result<string> validPayload = Ensure.Text(keyExchangePayload, ChatErrors.EmptyKeyExchangePayload)
            .MaxLength(DomainConstraints.KeyExchangePayloadMaxLength, ChatErrors.KeyExchangePayloadTooLong);
        if (validPayload.IsFailure)
        {
            return validPayload.Error;
        }

        KeyExchangeInitiatorUserId = actorUserId;
        KeyExchangePayload = validPayload.Value;
        return Result.Success();
    }

    private void AddMember(Guid userId) =>
        _members.Add(new ChatMember(Id, userId));
}

public sealed class ChatMember
{
    private ChatMember()
    {
    }

    internal ChatMember(Guid chatId, Guid userId)
    {
        ChatId = chatId;
        UserId = userId;
    }

    public Guid ChatId { get; private set; }
    public Guid UserId { get; private set; }
}
