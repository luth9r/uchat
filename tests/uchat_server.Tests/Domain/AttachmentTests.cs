using Shouldly;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Common;

namespace uchat_server.Tests.Domain;

public sealed class AttachmentTests
{
    [Fact]
    public void Create_WithValidData_Succeeds()
    {
        var chatId = Guid.NewGuid();
        var uploaderId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var result = Attachment.Create(chatId, uploaderId, 1024, "application/octet-stream", now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ChatId.ShouldBe(chatId);
        result.Value.UploaderId.ShouldBe(uploaderId);
        result.Value.SizeBytes.ShouldBe(1024);
        result.Value.ContentType.ShouldBe("application/octet-stream");
        result.Value.CreatedAtUtc.ShouldBe(now);
    }

    [Fact]
    public void Create_WithZeroSize_ReturnsEmptyFileError()
    {
        var result = Attachment.Create(Guid.NewGuid(), Guid.NewGuid(), 0, "image/png", DateTime.UtcNow);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(AttachmentErrors.EmptyFile);
    }

    [Fact]
    public void Create_ExceedingMaxSize_ReturnsFileTooLargeError()
    {
        var result = Attachment.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DomainConstraints.AttachmentMaxBytes + 1,
            "video/mp4",
            DateTime.UtcNow);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(AttachmentErrors.FileTooLarge);
    }

    [Fact]
    public void Create_WithEmptyChatOrUploader_ReturnsValidationErrors()
    {
        var emptyChat = Attachment.Create(Guid.Empty, Guid.NewGuid(), 10, "image/png", DateTime.UtcNow);
        emptyChat.IsFailure.ShouldBeTrue();
        emptyChat.Error.ShouldBe(AttachmentErrors.EmptyChatId);

        var emptyUploader = Attachment.Create(Guid.NewGuid(), Guid.Empty, 10, "image/png", DateTime.UtcNow);
        emptyUploader.IsFailure.ShouldBeTrue();
        emptyUploader.Error.ShouldBe(AttachmentErrors.EmptyUploaderId);
    }

    [Fact]
    public void Create_WithInvalidContentType_ReturnsValidationErrors()
    {
        var emptyType = Attachment.Create(Guid.NewGuid(), Guid.NewGuid(), 10, "   ", DateTime.UtcNow);
        emptyType.IsFailure.ShouldBeTrue();
        emptyType.Error.ShouldBe(AttachmentErrors.EmptyContentType);

        var longType = new string('a', DomainConstraints.AttachmentContentTypeMaxLength + 1);
        var tooLongType = Attachment.Create(Guid.NewGuid(), Guid.NewGuid(), 10, longType, DateTime.UtcNow);
        tooLongType.IsFailure.ShouldBeTrue();
        tooLongType.Error.ShouldBe(AttachmentErrors.ContentTypeTooLong);
    }
}
