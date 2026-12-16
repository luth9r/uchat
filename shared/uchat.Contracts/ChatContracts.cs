namespace uchat.Contracts;

public sealed record ChatDto(
    Guid ChatId,
    Guid PeerUserId,
    string PeerPublicKey,
    DateTime? LastMessageAtUtc,
    Guid? KeyExchangeInitiatorUserId = null,
    string? KeyExchangePayload = null);

public sealed record SetChatKeyExchangeRequest(string KeyExchangePayload);

public sealed record MessageReactionDto(
    string Emoji,
    int Count,
    bool ReactedByCurrentUser);

public sealed record MessageDto(
    Guid MessageId,
    Guid SenderId,
    string Content,
    DateTime SentAtUtc,
    bool IsEdited,
    bool IsDeleted,
    Guid? AttachmentId = null,
    IReadOnlyList<MessageReactionDto>? Reactions = null);

public sealed record ToggleReactionRequest(string Emoji);

public sealed record ToggleReactionResponse(
    Guid MessageId,
    IReadOnlyList<MessageReactionDto> Reactions);

public sealed record GetChatMessagesResponse(
    IReadOnlyList<MessageDto> Items,
    Guid? NextBeforeId,
    bool HasMore);

public sealed record SendMessageRequest(string Content, Guid? AttachmentId = null);

public sealed record SendMessageResponse(Guid MessageId, DateTime SentAtUtc);

public sealed record EditMessageRequest(string NewContent);

public sealed record RequestAttachmentUploadRequest(
    long SizeBytes,
    string ContentType = "application/octet-stream");

public sealed record RequestAttachmentUploadResponse(
    Guid AttachmentId,
    string UploadUrl,
    DateTime ExpiresAtUtc);

public sealed record GetAttachmentDownloadUrlResponse(
    Guid AttachmentId,
    string DownloadUrl,
    long SizeBytes,
    string ContentType,
    DateTime ExpiresAtUtc);
