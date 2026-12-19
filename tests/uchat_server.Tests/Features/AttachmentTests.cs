using Microsoft.Extensions.Configuration;
using Shouldly;
using uchat_blob;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;
using uchat_server.Features.Attachments;
using uchat_server.Features.Messages;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class AttachmentTests : SqliteTestBase
{
    private HmacBlobUrlSigner CreateSigner() => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Blob:SigningKey"] = "unit-test-signing-key-with-sufficient-entropy",
        }).Build(),
        TimeProvider);

    [Fact]
    public async Task RequestUploadAndDownloadUrls_WhenChatMemberAndBlobExists_Succeeds()
    {
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        var chat = await SeedChatAsync(alice, bob);
        var store = new InMemoryTestAttachmentStore();
        var bytes = "encrypted-photo-bytes"u8.ToArray();

        var uploadResult = await UploadAttachmentHandler.Handle(
            new UploadAttachment.Command(chat.Id, alice, bytes.Length, "application/octet-stream"),
            Db,
            CreateSigner(),
            TimeProvider,
            CancellationToken.None);

        uploadResult.IsSuccess.ShouldBeTrue();
        uploadResult.Value.UploadUrl.ShouldStartWith($"/blob/upload/{uploadResult.Value.AttachmentId}");

        await using var uploadStream = new MemoryStream(bytes);
        await store.SaveAsync(uploadResult.Value.AttachmentId, uploadStream);

        var downloadResult = await DownloadAttachmentHandler.Handle(
            new DownloadAttachment.Query(uploadResult.Value.AttachmentId, bob),
            Db,
            store,
            CreateSigner(),
            CancellationToken.None);

        downloadResult.IsSuccess.ShouldBeTrue();
        downloadResult.Value.DownloadUrl.ShouldStartWith($"/blob/download/{uploadResult.Value.AttachmentId}");
        downloadResult.Value.SizeBytes.ShouldBe(bytes.Length);
    }

    [Fact]
    public async Task RequestUpload_WhenNotMember_ReturnsNotChatMemberError()
    {
        var chat = await SeedChatAsync(Guid.NewGuid(), Guid.NewGuid());

        var result = await UploadAttachmentHandler.Handle(
            new UploadAttachment.Command(chat.Id, Guid.NewGuid(), 100, "application/octet-stream"),
            Db,
            CreateSigner(),
            TimeProvider,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(AttachmentErrors.NotChatMember);
    }

    [Fact]
    public async Task SendMessage_WithAttachmentFromAnotherChat_ReturnsInvalidAttachment()
    {
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        var chat1 = await SeedChatAsync(alice, bob);
        var chat2 = await SeedChatAsync(alice, Guid.NewGuid());
        var store = new InMemoryTestAttachmentStore();

        var uploadResult = await UploadAttachmentHandler.Handle(
            new UploadAttachment.Command(chat1.Id, alice, 4, "application/octet-stream"),
            Db,
            CreateSigner(),
            TimeProvider,
            CancellationToken.None);

        await using var stream = new MemoryStream([1, 2, 3, 4]);
        await store.SaveAsync(uploadResult.Value.AttachmentId, stream);

        var sendResult = await SendMessageHandler.Handle(
            new SendMessage.Command(chat2.Id, alice, "encrypted-caption", uploadResult.Value.AttachmentId),
            Db,
            store,
            TimeProvider,
            CancellationToken.None);

        sendResult.IsFailure.ShouldBeTrue();
        sendResult.Error.ShouldBe(MessageErrors.InvalidAttachment);
    }

    [Fact]
    public async Task Download_WhenBlobNotUploadedYet_ReturnsNotFoundError()
    {
        var alice = Guid.NewGuid();
        var chat = await SeedChatAsync(alice, Guid.NewGuid());
        var store = new InMemoryTestAttachmentStore();

        var uploadResult = await UploadAttachmentHandler.Handle(
            new UploadAttachment.Command(chat.Id, alice, 16, "application/octet-stream"),
            Db,
            CreateSigner(),
            TimeProvider,
            CancellationToken.None);

        var downloadResult = await DownloadAttachmentHandler.Handle(
            new DownloadAttachment.Query(uploadResult.Value.AttachmentId, alice),
            Db,
            store,
            CreateSigner(),
            CancellationToken.None);

        downloadResult.IsFailure.ShouldBeTrue();
        downloadResult.Error.ShouldBe(AttachmentErrors.NotFound);
    }

    [Fact]
    public async Task SendMessage_WhenAttachmentNotUploadedYet_ReturnsInvalidAttachment()
    {
        var alice = Guid.NewGuid();
        var chat = await SeedChatAsync(alice, Guid.NewGuid());
        var store = new InMemoryTestAttachmentStore();

        var uploadResult = await UploadAttachmentHandler.Handle(
            new UploadAttachment.Command(chat.Id, alice, 16, "application/octet-stream"),
            Db,
            CreateSigner(),
            TimeProvider,
            CancellationToken.None);

        var sendResult = await SendMessageHandler.Handle(
            new SendMessage.Command(chat.Id, alice, "caption", uploadResult.Value.AttachmentId),
            Db,
            store,
            TimeProvider,
            CancellationToken.None);

        sendResult.IsFailure.ShouldBeTrue();
        sendResult.Error.ShouldBe(MessageErrors.InvalidAttachment);
    }

    [Fact]
    public void Validators_RejectInvalidUploadAndDownloadRequests()
    {
        var uploadValidator = new UploadAttachment.Validator();
        var invalidUpload = uploadValidator.Validate(
            new UploadAttachment.Command(Guid.Empty, Guid.Empty, DomainConstraints.AttachmentMaxBytes + 1, " "));

        invalidUpload.IsValid.ShouldBeFalse();
        invalidUpload.Errors.Count.ShouldBe(4);

        var downloadValidator = new DownloadAttachment.Validator();
        var invalidDownload = downloadValidator.Validate(new DownloadAttachment.Query(Guid.Empty, Guid.Empty));

        invalidDownload.IsValid.ShouldBeFalse();
        invalidDownload.Errors.Count.ShouldBe(2);
    }

    private sealed class InMemoryTestAttachmentStore : IAttachmentStore
    {
        private readonly Dictionary<Guid, byte[]> _files = [];

        public async Task SaveAsync(Guid attachmentId, Stream content, CancellationToken cancellationToken = default)
        {
            using var ms = new MemoryStream();
            await content.CopyToAsync(ms, cancellationToken);
            _files[attachmentId] = ms.ToArray();
        }

        public Task<Stream?> OpenReadAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(_files.TryGetValue(attachmentId, out var data) ? new MemoryStream(data) : null);

        public Task DeleteAsync(Guid attachmentId, CancellationToken cancellationToken = default)
        {
            _files.Remove(attachmentId);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_files.ContainsKey(attachmentId));
    }
}
