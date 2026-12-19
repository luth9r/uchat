using System.Net;
using System.Security.Cryptography;
using Avalonia.Headless.XUnit;
using Shouldly;
using uchat.App.Services;
using uchat.App.Tests.TestSupport;
using uchat.App.ViewModels;
using uchat.Contracts;

namespace uchat.App.Tests;

public sealed class AttachmentTransferTests
{
    [Fact]
    public void EncryptAndDecryptBytes_RoundTripsAndDetectsTampering()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var plaintext = "binary-file-payload-\x00\x01\x02\xff"u8.ToArray();

        var encrypted1 = E2ECryptoService.EncryptBytes(plaintext, key);
        var encrypted2 = E2ECryptoService.EncryptBytes(plaintext, key);

        encrypted1.ShouldNotBe(encrypted2, "Each encryption must use a fresh random nonce.");
        E2ECryptoService.DecryptBytes(encrypted1, key).ShouldBe(plaintext);

        var tampered = (byte[])encrypted1.Clone();
        tampered[^1] ^= 0xFF;
        Should.Throw<AuthenticationTagMismatchException>(() => E2ECryptoService.DecryptBytes(tampered, key));
    }

    [Fact]
    public void MessagePayloadCodec_PlainTextWithoutAttachment_ReturnsUnchangedText()
    {
        var encoded = MessagePayloadCodec.Encode("Hello world", null);
        var (text, metadata) = MessagePayloadCodec.Decode(encoded, null);

        encoded.ShouldBe("Hello world");
        text.ShouldBe("Hello world");
        metadata.ShouldBeNull();
    }

    [Fact]
    public void MessagePayloadCodec_WithAttachment_RoundTripsMetadataAndCaption()
    {
        var attachmentId = Guid.NewGuid();
        var input = new AttachmentMetadata(attachmentId, "report.pdf", "application/pdf", 2048);

        var encoded = MessagePayloadCodec.Encode("See attached", input);
        var (text, decoded) = MessagePayloadCodec.Decode(encoded, attachmentId);

        text.ShouldBe("See attached");
        decoded.ShouldBe(input);
    }

    [Fact]
    public void MessagePayloadCodec_WithAttachmentIdAndPlainText_FallsBackGracefully()
    {
        var attachmentId = Guid.NewGuid();
        var (text, decoded) = MessagePayloadCodec.Decode("plain caption", attachmentId);

        text.ShouldBe("plain caption");
        decoded.ShouldNotBeNull();
        decoded.AttachmentId.ShouldBe(attachmentId);
        decoded.FileName.ShouldBe("attachment.bin");
    }

    [Fact]
    public async Task UploadEncryptedAndDownloadDecrypted_EndToEnd_EncryptsInTransitAndRestoresOriginalBytes()
    {
        var chatId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var key = RandomNumberGenerator.GetBytes(32);
        var plaintext = "secret-photo-bytes-12345"u8.ToArray();
        byte[]? storedBlob = null;

        var router = new FakeHttpRouter();
        router.Map(
            HttpMethod.Post,
            ApiRoutes.Chats.Attachments(chatId),
            _ => TestHttp.Json(
                HttpStatusCode.Created,
                new RequestAttachmentUploadResponse(
                    attachmentId,
                    $"http://127.0.0.1:5000/blob/upload/{attachmentId}?exp=999&maxBytes=100&sig=abc",
                    DateTime.UtcNow.AddMinutes(5))));
        router.Map(
            HttpMethod.Put,
            $"/blob/upload/{attachmentId}",
            req =>
            {
                storedBlob = req.Content!.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                return TestHttp.Empty(HttpStatusCode.NoContent);
            });
        router.Map(
            HttpMethod.Get,
            ApiRoutes.Attachments.ById(attachmentId),
            _ => TestHttp.Json(
                HttpStatusCode.OK,
                new GetAttachmentDownloadUrlResponse(
                    attachmentId,
                    $"http://127.0.0.1:5000/blob/download/{attachmentId}?exp=999&sig=def",
                    storedBlob?.LongLength ?? 0,
                    "application/octet-stream",
                    DateTime.UtcNow.AddMinutes(10))));
        router.Map(
            HttpMethod.Get,
            $"/blob/download/{attachmentId}",
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(storedBlob!),
            });

        using var handler = router.BuildHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var api = new UchatApiClient(http, ownsHttpClient: false);
        api.SetBearerToken("tok");

        var uploadResult = await AttachmentTransferService.UploadEncryptedAsync(
            api,
            chatId,
            key,
            "photo.png",
            "image/png",
            plaintext);

        uploadResult.IsSuccess.ShouldBeTrue();
        uploadResult.Value.ShouldNotBeNull();
        uploadResult.Value.AttachmentId.ShouldBe(attachmentId);
        uploadResult.Value.FileName.ShouldBe("photo.png");
        storedBlob.ShouldNotBeNull();
        storedBlob.ShouldNotBe(plaintext, "Blob stored on server must be encrypted.");

        var downloadResult = await AttachmentTransferService.DownloadAndDecryptAsync(api, attachmentId, key);
        downloadResult.IsSuccess.ShouldBeTrue();
        downloadResult.Value.ShouldBe(plaintext);

        var wrongKey = RandomNumberGenerator.GetBytes(32);
        var wrongKeyResult = await AttachmentTransferService.DownloadAndDecryptAsync(api, attachmentId, wrongKey);
        wrongKeyResult.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task UploadEncryptedAsync_EmptyPayload_FailsWithoutHttpCall()
    {
        var called = false;
        using var handler = new FakeHttpMessageHandler((_, _) =>
        {
            called = true;
            return Task.FromResult(TestHttp.Empty(HttpStatusCode.OK));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var api = new UchatApiClient(http, ownsHttpClient: false);

        var result = await AttachmentTransferService.UploadEncryptedAsync(
            api,
            Guid.NewGuid(),
            RandomNumberGenerator.GetBytes(32),
            "empty.txt",
            "text/plain",
            []);

        result.IsSuccess.ShouldBeFalse();
        called.ShouldBeFalse();
    }

    [Fact]
    public async Task MainViewModel_AttachSendAndDownloadFile_WorksEndToEnd()
    {
        var attachmentId = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        var fileBytes = "encrypted-document-content"u8.ToArray();
        byte[]? uploadedBlob = null;
        SendMessageRequest? capturedSend = null;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
        {
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Chats.Attachments(h.ChatId),
                _ => TestHttp.Json(
                    HttpStatusCode.Created,
                    new RequestAttachmentUploadResponse(
                        attachmentId,
                        $"http://127.0.0.1:5000/blob/upload/{attachmentId}?exp=999&maxBytes=1024&sig=abc",
                        DateTime.UtcNow.AddMinutes(5))));
            h.Router.Map(
                HttpMethod.Put,
                $"/blob/upload/{attachmentId}",
                req =>
                {
                    uploadedBlob = req.Content!.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                    return TestHttp.Empty(HttpStatusCode.NoContent);
                });
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Chats.Messages(h.ChatId),
                req =>
                {
                    capturedSend = TestHttp.ReadJsonAsync<SendMessageRequest>(req, CancellationToken.None).GetAwaiter().GetResult();
                    return TestHttp.Json(HttpStatusCode.Created, new SendMessageResponse(messageId, DateTime.UtcNow));
                });
            h.Router.Map(
                HttpMethod.Get,
                ApiRoutes.Attachments.ById(attachmentId),
                _ => TestHttp.Json(
                    HttpStatusCode.OK,
                    new GetAttachmentDownloadUrlResponse(
                        attachmentId,
                        $"http://127.0.0.1:5000/blob/download/{attachmentId}?exp=999&sig=def",
                        uploadedBlob?.LongLength ?? 0,
                        "application/octet-stream",
                        DateTime.UtcNow.AddMinutes(10))));
            h.Router.Map(
                HttpMethod.Get,
                $"/blob/download/{attachmentId}",
                _ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(uploadedBlob!),
                });
        });

        harness.ViewModel.AttachFile("notes.txt", "text/plain", fileBytes);
        harness.ViewModel.HasPendingAttachment.ShouldBeTrue();
        harness.ViewModel.PendingAttachmentSummary.ShouldContain("notes.txt");

        harness.ViewModel.MessageDraft = "Here is the file";
        await harness.ViewModel.SendMessageCommand.ExecuteAsync(null);

        harness.ViewModel.HasPendingAttachment.ShouldBeFalse();
        capturedSend.ShouldNotBeNull();
        capturedSend.AttachmentId.ShouldBe(attachmentId);
        uploadedBlob.ShouldNotBeNull();
        uploadedBlob.ShouldNotBe(fileBytes);

        var vmMsg = harness.ViewModel.SelectedChat!.Messages.Single(m => m.MessageId == messageId);
        vmMsg.HasAttachment.ShouldBeTrue();
        vmMsg.AttachmentFileName.ShouldBe("notes.txt");
        vmMsg.Text.ShouldBe("Here is the file");

        var downloaded = await harness.ViewModel.DownloadAttachmentAsync(vmMsg);
        downloaded.ShouldBe(fileBytes);
        vmMsg.IsDownloadingAttachment.ShouldBeFalse();
    }

    [Fact]
    public void ClientConfig_Load_ReadsJsonAndFallsBackOnMissingOrMalformedFile()
    {
        using var tempDir = new TempDirectoryScope();
        var configPath = tempDir.FilePath("client.config.json");
        File.WriteAllText(configPath, """
            {
              "DefaultServerUrl": "https://chat.example.com:8443",
              "MaxAttachmentBytes": 1048576,
              "HistoryPageSize": 25
            }
            """);

        var loaded = ClientConfig.Load(configPath);
        loaded.DefaultServerUrl.ShouldBe("https://chat.example.com:8443");
        loaded.MaxAttachmentBytes.ShouldBe(1048576);
        loaded.HistoryPageSize.ShouldBe(25);

        var missing = ClientConfig.Load(tempDir.FilePath("missing.json"));
        missing.DefaultServerUrl.ShouldBe("http://127.0.0.1:5000");
        missing.MaxAttachmentBytes.ShouldBe(50L * 1024 * 1024);
        missing.HistoryPageSize.ShouldBe(50);
    }

    [Fact]
    public async Task MainViewModel_AttachAndSendMultipleFiles_UploadsAllEncryptedAndAttachesCaptionToFirst()
    {
        var attachment1 = Guid.NewGuid();
        var attachment2 = Guid.NewGuid();
        var msg1 = Guid.NewGuid();
        var msg2 = Guid.NewGuid();
        var file1 = "first-file-bytes"u8.ToArray();
        var file2 = "second-file-bytes"u8.ToArray();
        var grantIndex = 0;
        var sentRequests = new List<SendMessageRequest>();

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
        {
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Chats.Attachments(h.ChatId),
                _ =>
                {
                    var id = Interlocked.Increment(ref grantIndex) == 1 ? attachment1 : attachment2;
                    return TestHttp.Json(
                        HttpStatusCode.Created,
                        new RequestAttachmentUploadResponse(
                            id,
                            $"http://127.0.0.1:5000/blob/upload/{id}?exp=999&maxBytes=1024&sig=abc",
                            DateTime.UtcNow.AddMinutes(5)));
                });
            h.Router.Map(
                HttpMethod.Put,
                $"/blob/upload/{attachment1}",
                _ => TestHttp.Empty(HttpStatusCode.NoContent));
            h.Router.Map(
                HttpMethod.Put,
                $"/blob/upload/{attachment2}",
                _ => TestHttp.Empty(HttpStatusCode.NoContent));
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Chats.Messages(h.ChatId),
                req =>
                {
                    var body = TestHttp.ReadJsonAsync<SendMessageRequest>(req, CancellationToken.None).GetAwaiter().GetResult();
                    sentRequests.Add(body!);
                    var msgId = sentRequests.Count == 1 ? msg1 : msg2;
                    return TestHttp.Json(HttpStatusCode.Created, new SendMessageResponse(msgId, DateTime.UtcNow));
                });
        });

        harness.ViewModel.AttachFile("one.txt", "text/plain", file1);
        harness.ViewModel.AttachFile("two.bin", "application/octet-stream", file2);
        harness.ViewModel.PendingAttachments.Count.ShouldBe(2);
        harness.ViewModel.PendingAttachmentSummary.ShouldContain("2 files");

        harness.ViewModel.MessageDraft = "Batch caption";
        await harness.ViewModel.SendMessageCommand.ExecuteAsync(null);

        harness.ViewModel.HasPendingAttachment.ShouldBeFalse();
        harness.ViewModel.PendingAttachments.ShouldBeEmpty();
        sentRequests.Count.ShouldBe(2);
        sentRequests[0].AttachmentId.ShouldBe(attachment1);
        sentRequests[1].AttachmentId.ShouldBe(attachment2);

        var chatMessages = harness.ViewModel.SelectedChat!.Messages;
        chatMessages.Count.ShouldBe(2);
        chatMessages[0].AttachmentFileName.ShouldBe("one.txt");
        chatMessages[0].Text.ShouldBe("Batch caption");
        chatMessages[1].AttachmentFileName.ShouldBe("two.bin");
        chatMessages[1].Text.ShouldBeEmpty();
    }

    [AvaloniaFact]
    public async Task MainViewModel_LoadAttachmentPreviewAsync_DecodesEncryptedImageToBitmap()
    {
        byte[] valid1x1Png =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
            0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
            0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
            0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
            0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
            0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
            0x42, 0x60, 0x82,
        ];

        var attachmentId = Guid.NewGuid();
        byte[]? encryptedBlob = null;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
        {
            h.Router.Map(
                HttpMethod.Get,
                ApiRoutes.Attachments.ById(attachmentId),
                _ => TestHttp.Json(
                    HttpStatusCode.OK,
                    new GetAttachmentDownloadUrlResponse(
                        attachmentId,
                        $"http://127.0.0.1:5000/blob/download/{attachmentId}?exp=999&sig=def",
                        encryptedBlob?.LongLength ?? 0,
                        "application/octet-stream",
                        DateTime.UtcNow.AddMinutes(10))));
            h.Router.Map(
                HttpMethod.Get,
                $"/blob/download/{attachmentId}",
                _ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(encryptedBlob!),
                });
        });

        encryptedBlob = E2ECryptoService.EncryptBytes(valid1x1Png, harness.ViewModel.SelectedChat!.SharedKey);
        var msg = new MessageItemViewModel(
            Guid.NewGuid(),
            harness.PeerId,
            "Alice",
            string.Empty,
            DateTime.UtcNow,
            isMine: false,
            isEdited: false,
            isDeleted: false,
            attachmentId: attachmentId,
            attachmentFileName: "preview.png",
            attachmentSizeBytes: valid1x1Png.Length);

        msg.IsImageAttachment.ShouldBeTrue();
        await harness.ViewModel.LoadAttachmentPreviewAsync(msg);

        msg.HasAttachmentPreview.ShouldBeTrue();
        msg.AttachmentPreviewBitmap.ShouldNotBeNull();
        msg.AttachmentPreviewBitmap.PixelSize.Width.ShouldBe(1);
    }
}
