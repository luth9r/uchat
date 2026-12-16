using uchat_server.Domain.Common;

namespace uchat_server.Domain.Attachments;

public static class AttachmentErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Attachment.NotFound", "Attachment was not found.");

    public static readonly Error NotChatMember =
        Error.Forbidden("Attachment.NotChatMember", "User is not a member of this chat.");

    public static readonly Error EmptyChatId =
        Error.Validation("Attachment.EmptyChatId", "Chat id must not be empty.");

    public static readonly Error EmptyUploaderId =
        Error.Validation("Attachment.EmptyUploaderId", "Uploader id must not be empty.");

    public static readonly Error EmptyFile =
        Error.Validation("Attachment.EmptyFile", "Attachment file must not be empty.");

    public static readonly Error FileTooLarge =
        Error.Validation("Attachment.FileTooLarge", $"Attachment size must not exceed {DomainConstraints.AttachmentMaxBytes} bytes.");

    public static readonly Error EmptyContentType =
        Error.Validation("Attachment.EmptyContentType", "Content type must not be empty.");

    public static readonly Error ContentTypeTooLong =
        Error.Validation("Attachment.ContentTypeTooLong", $"Content type must not exceed {DomainConstraints.AttachmentContentTypeMaxLength} characters.");
}

public sealed class Attachment : Entity
{
    private Attachment()
    {
    }

    private Attachment(
        Guid chatId,
        Guid uploaderId,
        long sizeBytes,
        string contentType,
        DateTime createdAtUtc)
    {
        ChatId = chatId;
        UploaderId = uploaderId;
        SizeBytes = sizeBytes;
        ContentType = contentType;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid ChatId { get; private set; }
    public Guid UploaderId { get; private set; }
    public long SizeBytes { get; private set; }
    public string ContentType { get; private set; } = "application/octet-stream";
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<Attachment> Create(
        Guid chatId,
        Guid uploaderId,
        long sizeBytes,
        string contentType,
        DateTime createdAtUtc)
    {
        if (chatId == Guid.Empty)
        {
            return AttachmentErrors.EmptyChatId;
        }

        if (uploaderId == Guid.Empty)
        {
            return AttachmentErrors.EmptyUploaderId;
        }

        if (sizeBytes <= 0)
        {
            return AttachmentErrors.EmptyFile;
        }

        if (sizeBytes > DomainConstraints.AttachmentMaxBytes)
        {
            return AttachmentErrors.FileTooLarge;
        }

        Result<string> validContentType = Ensure.Text(contentType, AttachmentErrors.EmptyContentType)
            .MaxLength(DomainConstraints.AttachmentContentTypeMaxLength, AttachmentErrors.ContentTypeTooLong);

        if (validContentType.IsFailure)
        {
            return validContentType.Error;
        }

        return new Attachment(chatId, uploaderId, sizeBytes, validContentType.Value, createdAtUtc);
    }
}
