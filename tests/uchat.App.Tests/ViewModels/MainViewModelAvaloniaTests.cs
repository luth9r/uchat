using System.Net;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using Shouldly;
using uchat.App.Services;
using uchat.App.Tests.TestSupport;
using uchat.App.ViewModels;
using uchat.Contracts;

namespace uchat.App.Tests;

[Collection("AvaloniaUi")]
public sealed class MainViewModelAvaloniaTests
{
    private const int ExpectedAvatarWidth = 1;
    private const int ExpectedAvatarHeight = 1;

    // Standard 1x1 transparent RGBA PNG (verified by Skia Bitmap decoder)
    private static readonly byte[] Valid1x1Png =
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

    [AvaloniaFact]
    public async Task SseEvent_ChatCreated_AddsNewChatWithDerivedPeerKey()
    {
        using var sseStream = new ControllableSseStream();
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            sseHandlerFactory: (_, _) => CreateOpenSseHandler(sseStream));

        var newChatId = Guid.NewGuid();
        var newPeerId = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(new
        {
            ChatId = newChatId,
            Payload = new
            {
                IssuerUserId = harness.UserId,
                ConsumerUserId = newPeerId,
                IssuerPublicKey = harness.OwnPublicKey,
                ConsumerPublicKey = harness.PeerPublicKey,
            },
        });

        sseStream.PushEvent("chat.created", payload);

        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.Chats.Any(c => c.ChatId == newChatId),
            "chat.created SSE event to add chat");

        var createdChat = harness.ViewModel.Chats.Single(c => c.ChatId == newChatId);
        var expectedFallbackKey = E2ECryptoService.DeriveEcdhFallbackKey(harness.PeerKeyPair, harness.OwnPublicKey);
        createdChat.PeerUserId.ShouldBe(newPeerId, "Created chat should resolve non-self peer user ID.");
        createdChat.SharedKey.ShouldBe(expectedFallbackKey, "Created chat should derive ECDH fallback shared key from peer public key.");
    }

    [AvaloniaFact]
    public async Task SseEvent_MessageSent_FetchesAndDecryptsIncomingMessage()
    {
        var incomingId = Guid.NewGuid();
        var sentAt = new DateTime(2026, 12, 1, 15, 30, 0, DateTimeKind.Utc);

        using var sseStream = new ControllableSseStream();
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            sseHandlerFactory: (_, _) => CreateOpenSseHandler(sseStream));

        harness.Router.Map(
            HttpMethod.Get,
            ApiRoutes.Chats.Messages(harness.ChatId, beforeId: null, limit: 20),
            _ => TestHttp.Json(
                HttpStatusCode.OK,
                new GetChatMessagesResponse(
                    [new MessageDto(incomingId, harness.PeerId, harness.EncryptFromPeer("Live ping"), sentAt, false, false)],
                    null,
                    false)));

        sseStream.PushEvent(
            "message.sent",
            JsonSerializer.Serialize(new { ChatId = harness.ChatId, Payload = new { MessageId = incomingId } }));

        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.SelectedChat!.Messages.Count == 1,
            "message.sent SSE event to append decrypted message");

        harness.ViewModel.SelectedChat!.Messages[0].Text.ShouldBe("Live ping", "Incoming SSE message should be decrypted.");
        harness.ViewModel.SelectedChat.LastMessagePreview.ShouldBe("Live ping", "Preview should update from live message.");
    }

    [AvaloniaFact]
    public async Task SseEvent_MessageEdited_UpdatesExistingMessageAndPreview()
    {
        var msgId = Guid.NewGuid();
        var sentAt = new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);

        using var sseStream = new ControllableSseStream();
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            configureRoutes: h =>
                h.Router.Map(HttpMethod.Get, ApiRoutes.Chats.Messages(h.ChatId), _ =>
                    TestHttp.Json(
                        HttpStatusCode.OK,
                        new GetChatMessagesResponse(
                            [new MessageDto(msgId, h.PeerId, h.EncryptFromPeer("Initial"), sentAt, IsEdited: false, IsDeleted: false)],
                            null,
                            false))),
            sseHandlerFactory: (_, _) => CreateOpenSseHandler(sseStream));

        harness.Router.Map(
            HttpMethod.Get,
            ApiRoutes.Chats.Messages(harness.ChatId),
            _ => TestHttp.Json(
                HttpStatusCode.OK,
                new GetChatMessagesResponse(
                    [new MessageDto(msgId, harness.PeerId, harness.EncryptFromPeer("Updated via SSE"), sentAt, IsEdited: true, IsDeleted: false)],
                    null,
                    false)));

        sseStream.PushEvent(
            "message.edited",
            JsonSerializer.Serialize(new { ChatId = harness.ChatId, Payload = new { MessageId = msgId } }));

        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.SelectedChat!.Messages[0].IsEdited,
            "message.edited SSE event to update message");

        var msg = harness.ViewModel.SelectedChat!.Messages[0];
        msg.Text.ShouldBe("Updated via SSE", "Message body should update from server.");
        harness.ViewModel.SelectedChat.LastMessagePreview.ShouldBe("Updated via SSE", "Preview should update after SSE edit.");
    }

    [AvaloniaFact]
    public async Task SseEvent_MessageDeleted_MarksMessageDeletedAndUpdatesPreview()
    {
        var msgId = Guid.NewGuid();
        var sentAt = new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc);

        using var sseStream = new ControllableSseStream();
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            configureRoutes: h =>
                h.Router.Map(HttpMethod.Get, ApiRoutes.Chats.Messages(h.ChatId), _ =>
                    TestHttp.Json(
                        HttpStatusCode.OK,
                        new GetChatMessagesResponse(
                            [new MessageDto(msgId, h.PeerId, h.EncryptFromPeer("Will be deleted"), sentAt, false, false)],
                            null,
                            false))),
            sseHandlerFactory: (_, _) => CreateOpenSseHandler(sseStream));

        sseStream.PushEvent(
            "message.deleted",
            JsonSerializer.Serialize(new { ChatId = harness.ChatId, Payload = new { MessageId = msgId } }));

        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.SelectedChat!.Messages[0].IsDeleted,
            "message.deleted SSE event to mark message deleted");

        var msg = harness.ViewModel.SelectedChat!.Messages[0];
        msg.Text.ShouldBe("Message deleted", "Deleted message text should use placeholder.");
        harness.ViewModel.SelectedChat.LastMessagePreview.ShouldBe("Message deleted", "Preview should update to deleted placeholder.");
    }

    [AvaloniaFact]
    public async Task SseEvent_SessionRevoked_ResetsSessionAndSetsExpiryError()
    {
        using var sseStream = new ControllableSseStream();
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            sseHandlerFactory: (_, _) => CreateOpenSseHandler(sseStream));

        sseStream.PushEvent("session.revoked", """{"reason":"superseded"}""");

        await UiWaitHelper.WaitUntilAsync(
            () => !harness.ViewModel.IsAuthenticated,
            "session.revoked SSE event to log out session");

        harness.ViewModel.AuthError.ShouldBe(
            "Session expired or signed in from another device.",
            "Revoked session should display explanatory AuthError.");
        harness.ViewModel.Chats.ShouldBeEmpty("Revoked session should clear chat list.");
    }

    [AvaloniaFact]
    public async Task GenerateInviteCommand_PopulatesCodeUriAndValidQrBitmap()
    {
        var expiresAt = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Invites.Create,
                _ => TestHttp.Json(
                    HttpStatusCode.Created,
                    new CreateInviteResponse(Guid.NewGuid(), "CODE42", "uchat://invite/chat/CODE42", InviteType.DirectChat, expiresAt))));

        harness.ViewModel.InviteTypeIndex = 1;
        await harness.ViewModel.GenerateInviteCommand.ExecuteAsync(null);

        harness.ViewModel.GeneratedInviteCode.ShouldBe("CODE42", "Invite code should match server response.");
        harness.ViewModel.GeneratedInviteUri.ShouldBe("uchat://invite/chat/CODE42", "Invite URI should match server response.");
        harness.ViewModel.GeneratedQrBitmap.ShouldNotBeNull("QR bitmap should render via Skia.");
        harness.ViewModel.GeneratedQrBitmap.PixelSize.Width.ShouldBeGreaterThan(0, "QR bitmap should have non-zero width.");
        harness.ViewModel.GeneratedQrBitmap.PixelSize.Height.ShouldBe(
            harness.ViewModel.GeneratedQrBitmap.PixelSize.Width,
            "QR bitmap should be square.");
    }

    [AvaloniaFact]
    public async Task SetContactAvatarAsync_WithValidPngStream_LoadsAvatarBitmapAndPersistsManagedFile()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();

        await using var stream = new MemoryStream(Valid1x1Png);
        await harness.ViewModel.SetContactAvatarAsync(stream, "avatar.png");

        var chat = harness.ViewModel.SelectedChat!;
        chat.HasAvatarImage.ShouldBeTrue("Valid PNG stream should populate HasAvatarImage.");
        chat.AvatarBitmap!.PixelSize.Width.ShouldBe(ExpectedAvatarWidth, "Loaded bitmap width should match PNG dimensions.");
        chat.AvatarBitmap.PixelSize.Height.ShouldBe(ExpectedAvatarHeight, "Loaded bitmap height should match PNG dimensions.");
        File.Exists(harness.Store.GetContactAvatarPath(harness.PeerId)).ShouldBeTrue("Managed avatar file should persist on disk.");
    }

    private static FakeHttpMessageHandler CreateOpenSseHandler(ControllableSseStream sseStream) =>
        new((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(sseStream),
            }));
}
