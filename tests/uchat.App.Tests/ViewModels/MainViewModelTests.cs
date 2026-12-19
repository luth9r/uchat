using System.Net;
using Avalonia.Headless.XUnit;
using FluentAvalonia.UI.Controls;
using Shouldly;
using uchat.App.Models;
using uchat.App.Services;
using uchat.App.Tests.TestSupport;
using uchat.App.ViewModels;
using uchat.Contracts;

namespace uchat.App.Tests;

public sealed class MainViewModelTests
{
    [Fact]
    public async Task Constructor_WithSavedUserId_PrepopulatesUserIdAndHidesManualInput()
    {
        var savedUserId = Guid.NewGuid();
        await using var harness = CreateUnauthenticated(seedStore: store => store.SaveUserId(savedUserId));

        harness.ViewModel.HasSavedUserId.ShouldBeTrue("Saved user ID flag should be set.");
        harness.ViewModel.ShowUserIdInput.ShouldBeFalse("Manual Account ID input should start collapsed when saved.");
        harness.ViewModel.UserIdInput.ShouldBe(savedUserId.ToString(), "UserIdInput should be pre-filled from store.");
    }

    [Fact]
    public async Task Constructor_WithoutSavedUserId_ShowsManualInputAndLoadsSavedServerUrl()
    {
        await using var harness = CreateUnauthenticated(seedStore: store => store.SaveLastServerUrl("http://10.0.0.5:7070"));

        harness.ViewModel.HasSavedUserId.ShouldBeFalse("No saved user ID should be flagged.");
        harness.ViewModel.ShowUserIdInput.ShouldBeTrue("Manual Account ID input should be shown when none is saved.");
        harness.ViewModel.CanEditServerUrl.ShouldBeTrue("Server URL should remain editable when no CLI server URL was passed.");
        harness.ViewModel.ServerUrl.ShouldBe("http://10.0.0.5:7070", "ServerUrl should restore saved last server URL.");
    }

    [Fact]
    public async Task Constructor_WithInitialServerUrl_LocksServerUrlEditing()
    {
        await using var harness = CreateUnauthenticated(
            initialServerUrl: "http://127.0.0.1:8080",
            seedStore: store => store.SaveLastServerUrl("http://10.0.0.5:7070"));

        harness.ViewModel.CanEditServerUrl.ShouldBeFalse("Explicit CLI server URL should lock ServerUrl editing.");
        harness.ViewModel.ServerUrl.ShouldBe("http://127.0.0.1:8080", "Explicit CLI server URL should override stored URL.");
    }

    [Fact]
    public async Task ToggleAuthModeCommand_FlipsRegisterModeAndClearsAuthError()
    {
        await using var harness = CreateUnauthenticated();
        harness.ViewModel.AuthError = "Previous error";

        harness.ViewModel.ToggleAuthModeCommand.Execute(null);

        harness.ViewModel.IsRegisterMode.ShouldBeTrue("Toggling should switch into register mode.");
        harness.ViewModel.AuthError.ShouldBeNull("Switching auth mode should clear stale AuthError.");
    }

    [Fact]
    public async Task ToggleUserIdInputCommand_TogglesBetweenEmptyManualEntryAndSavedAccount()
    {
        var savedUserId = Guid.NewGuid();
        await using var harness = CreateUnauthenticated(seedStore: store => store.SaveUserId(savedUserId));
        harness.ViewModel.AuthError = "Old error";

        harness.ViewModel.ToggleUserIdInputCommand.Execute(null);
        harness.ViewModel.ShowUserIdInput.ShouldBeTrue("First toggle should reveal manual Account ID entry.");
        harness.ViewModel.UserIdInput.ShouldBeEmpty("Manual entry should start empty.");
        harness.ViewModel.AuthError.ShouldBeNull("Toggling should clear AuthError.");

        harness.ViewModel.ToggleUserIdInputCommand.Execute(null);
        harness.ViewModel.ShowUserIdInput.ShouldBeFalse("Second toggle should return to saved account summary.");
        harness.ViewModel.UserIdInput.ShouldBe(savedUserId.ToString(), "Returning should restore saved UserId from store.");
    }

    [Fact]
    public async Task SubmitAuthCommand_WhenMasterPasswordEmpty_SetsPasswordRequiredError()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated();
        harness.ViewModel.MasterPasswordInput = "   ";

        await harness.ViewModel.SubmitAuthCommand.ExecuteAsync(null);

        harness.ViewModel.AuthError.ShouldBe("Master password is required.", "Blank master password should fail validation.");
        harness.ViewModel.IsAuthenticated.ShouldBeFalse("Validation failure must leave user unauthenticated.");
    }

    [Fact]
    public async Task SubmitAuthCommand_WhenServerUrlInvalid_SetsInvalidUrlError()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated();
        harness.ViewModel.MasterPasswordInput = "Secret!123";
        harness.ViewModel.ServerUrl = "not-a-valid-url";

        await harness.ViewModel.SubmitAuthCommand.ExecuteAsync(null);

        harness.ViewModel.AuthError.ShouldBe("Invalid server URL.", "Malformed URL should fail validation.");
        harness.ViewModel.IsAuthenticated.ShouldBeFalse("Validation failure must leave user unauthenticated.");
    }

    [Fact]
    public async Task SubmitAuthCommand_InRegisterModeWithBlankInvite_SetsInviteRequiredError()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated();
        harness.ViewModel.ServerUrl = "http://127.0.0.1:5000";
        harness.ViewModel.IsRegisterMode = true;
        harness.ViewModel.MasterPasswordInput = "Secret!123";
        harness.ViewModel.InviteCodeInput = "   ";

        await harness.ViewModel.SubmitAuthCommand.ExecuteAsync(null);

        harness.ViewModel.AuthError.ShouldBe("Invite code is required.", "Registration without invite code should fail validation.");
        harness.ViewModel.IsAuthenticated.ShouldBeFalse("Validation failure must leave user unauthenticated.");
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public async Task SubmitAuthCommand_InRegisterModeWithBlankConfirmPassword_SetsConfirmRequiredError()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated();
        harness.ViewModel.ServerUrl = "http://127.0.0.1:5000";
        harness.ViewModel.IsRegisterMode = true;
        harness.ViewModel.InviteCodeInput = "INVITE123";
        harness.ViewModel.MasterPasswordInput = "Secret!123";
        harness.ViewModel.ConfirmMasterPasswordInput = string.Empty;

        await harness.ViewModel.SubmitAuthCommand.ExecuteAsync(null);

        harness.ViewModel.AuthError.ShouldBe("Please confirm your master password.");
        harness.ViewModel.IsAuthenticated.ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task SubmitAuthCommand_InRegisterModeWithMismatchedPasswords_SetsMismatchError()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated();
        harness.ViewModel.ServerUrl = "http://127.0.0.1:5000";
        harness.ViewModel.IsRegisterMode = true;
        harness.ViewModel.InviteCodeInput = "INVITE123";
        harness.ViewModel.MasterPasswordInput = "Secret!123";
        harness.ViewModel.ConfirmMasterPasswordInput = "Secret!124";

        await harness.ViewModel.SubmitAuthCommand.ExecuteAsync(null);

        harness.ViewModel.AuthError.ShouldBe("Master passwords do not match.");
        harness.ViewModel.IsAuthenticated.ShouldBeFalse();
    }

    [Theory]
    [InlineData("bad-uuid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task SubmitAuthCommand_InLoginModeWithInvalidUserId_SetsUuidRequiredError(string invalidUserId)
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated();
        harness.ViewModel.ServerUrl = "http://127.0.0.1:5000";
        harness.ViewModel.IsRegisterMode = false;
        harness.ViewModel.MasterPasswordInput = "Secret!123";
        harness.ViewModel.UserIdInput = invalidUserId;

        await harness.ViewModel.SubmitAuthCommand.ExecuteAsync(null);

        harness.ViewModel.AuthError.ShouldBe("Valid Account ID (UUID) is required.", "Malformed or empty UUID should fail login validation.");
        harness.ViewModel.IsAuthenticated.ShouldBeFalse("Validation failure must leave user unauthenticated.");
    }

    [Fact]
    public async Task SubmitAuthCommand_RegisterWithInviteUri_ExtractsCodePersistsSessionAndDecryptsHistory()
    {
        var userId = Guid.NewGuid();
        var msgId = Guid.NewGuid();
        var sentAt = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        string? capturedInviteCode = null;
        string? encryptedIncoming = null;
        string? keyExchangePayload = null;

        await using var harness = MainViewModelTestHarness.CreateUnauthenticated();
        harness.Router.Map(HttpMethod.Post, ApiRoutes.Auth.Register, async (req, ct) =>
        {
            var body = (await TestHttp.ReadJsonAsync<RegisterRequest>(req, ct))!;
            capturedInviteCode = body.InviteCode;
            var (shared, payload) = E2ECryptoService.EstablishHybridChatKey(harness.PeerKeyPair, body.PublicKey);
            keyExchangePayload = payload;
            encryptedIncoming = E2ECryptoService.EncryptMessage("Hello E2E!", shared);
            return TestHttp.Json(HttpStatusCode.OK, new AuthResponse(userId, "tok-register", body.PublicKey, body.EncryptedPrivateKey));
        });
        harness.Router.Map(
            HttpMethod.Get,
            ApiRoutes.Chats.List,
            _ => TestHttp.Json(HttpStatusCode.OK, new[]
            {
                new ChatDto(harness.ChatId, harness.PeerId, harness.PeerPublicKey, sentAt, harness.PeerId, keyExchangePayload),
            }));
        harness.Router.Map(
            HttpMethod.Get,
            ApiRoutes.Chats.Messages(harness.ChatId),
            _ => TestHttp.Json(
                HttpStatusCode.OK,
                new GetChatMessagesResponse(
                    [new MessageDto(msgId, harness.PeerId, encryptedIncoming!, sentAt, false, false)],
                    null,
                    false)));

        var vm = harness.ViewModel;
        vm.ServerUrl = "http://192.168.1.42:5000";
        vm.IsRegisterMode = true;
        vm.InviteCodeInput = "uchat://invite/register/INVITE123";
        vm.MasterPasswordInput = "StrongMaster!1";
        vm.ConfirmMasterPasswordInput = "StrongMaster!1";

        await vm.SubmitAuthCommand.ExecuteAsync(null);

        capturedInviteCode.ShouldBe("INVITE123", "Registration should extract bare invite code from URI.");
        vm.IsAuthenticated.ShouldBeTrue("Registration success should mark view model authenticated.");
        vm.CurrentUserId.ShouldBe(userId, "CurrentUserId should match server response.");
        vm.MasterPasswordInput.ShouldBeEmpty("Master password input should be cleared after authentication.");
        vm.ConfirmMasterPasswordInput.ShouldBeEmpty("Confirm master password input should be cleared after authentication.");
        vm.SelectedChat.ShouldNotBeNull("Initial chat should be auto-selected.");
        vm.SelectedChat.Messages.Count.ShouldBe(1, "Initial message history should load.");
        vm.SelectedChat.Messages[0].Text.ShouldBe("Hello E2E!", "Incoming message should be decrypted.");
        vm.SelectedChat.LastMessagePreview.ShouldBe("Hello E2E!", "Chat preview should reflect decrypted message.");

        var reloadedStore = new LocalAccountStore(harness.TempDir.FilePath("profile.json"));
        reloadedStore.GetUserId().ShouldBe(userId, "User ID should be persisted locally.");
        reloadedStore.GetLastServerUrl().ShouldBe("http://192.168.1.42:5000", "Editable server URL should be persisted.");
    }

    [Fact]
    public async Task SubmitAuthCommand_LoginWithWrongPasswordForVaultKey_SetsDecryptErrorAndStaysUnauthenticated()
    {
        var userId = Guid.NewGuid();
        var (keyPair, publicKey, encryptedPrivateKey) = E2ECryptoService.CreateAccountKeys("ActualVaultPass!1");
        keyPair.Dispose();

        await using var harness = MainViewModelTestHarness.CreateUnauthenticated(configureRoutes: router =>
            router.Map(
                HttpMethod.Post,
                ApiRoutes.Auth.Login,
                _ => TestHttp.Json(HttpStatusCode.OK, new AuthResponse(userId, "tok", publicKey, encryptedPrivateKey))));

        harness.ViewModel.UserIdInput = userId.ToString();
        harness.ViewModel.MasterPasswordInput = "DifferentPassword!2";

        await harness.ViewModel.SubmitAuthCommand.ExecuteAsync(null);

        harness.ViewModel.IsAuthenticated.ShouldBeFalse("Failed private key decryption must prevent session entry.");
        harness.ViewModel.AuthError.ShouldBe("Failed to decrypt private key with this password.", "Wrong vault password should show decrypt error.");
    }

    [Fact]
    public async Task SubmitAuthCommand_WhenServerReturnsError_SetsAuthErrorAndStaysUnauthenticated()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated(configureRoutes: router =>
            router.Map(
                HttpMethod.Post,
                ApiRoutes.Auth.Login,
                _ => TestHttp.Problem(HttpStatusCode.Unauthorized, """{"detail":"Invalid account credentials."}""")));

        harness.ViewModel.UserIdInput = Guid.NewGuid().ToString();
        harness.ViewModel.MasterPasswordInput = "MasterPass!1";

        await harness.ViewModel.SubmitAuthCommand.ExecuteAsync(null);

        harness.ViewModel.IsAuthenticated.ShouldBeFalse("Server rejection must keep user unauthenticated.");
        harness.ViewModel.AuthError.ShouldBe("Invalid account credentials.", "Server ProblemDetails error should surface as AuthError.");
    }

    [Fact]
    public async Task SendMessageCommand_EncryptsPayloadForPeerClearsDraftAndUpdatesPreview()
    {
        var sentMsgId = Guid.NewGuid();
        var sentAt = new DateTime(2026, 12, 1, 14, 0, 0, DateTimeKind.Utc);
        string? capturedCiphertext = null;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(HttpMethod.Post, ApiRoutes.Chats.Messages(h.ChatId), async (req, ct) =>
            {
                var body = (await TestHttp.ReadJsonAsync<SendMessageRequest>(req, ct))!;
                capturedCiphertext = body.Content;
                return TestHttp.Json(HttpStatusCode.Created, new SendMessageResponse(sentMsgId, sentAt));
            }));

        harness.ViewModel.MessageDraft = "  Secret message  ";
        await harness.ViewModel.SendMessageCommand.ExecuteAsync(null);

        harness.ViewModel.MessageDraft.ShouldBeEmpty("Composer draft should clear after sending.");
        harness.ViewModel.SelectedChat!.Messages.Count.ShouldBe(1, "Sent message should append to chat.");
        harness.ViewModel.SelectedChat.Messages[0].Text.ShouldBe("Secret message", "Local message bubble should show trimmed plaintext.");
        harness.ViewModel.SelectedChat.LastMessagePreview.ShouldBe("You: Secret message", "Chat preview should prefix sent message with 'You:'.");
        capturedCiphertext.ShouldNotBeNull("API should receive encrypted content.");
        harness.DecryptForPeer(capturedCiphertext).ShouldBe("Secret message", "Peer must be able to decrypt captured ciphertext.");
    }

    [Fact]
    public async Task SendMessageCommand_WhenServerFails_RestoresDraftAndShowsErrorBanner()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Chats.Messages(h.ChatId),
                _ => TestHttp.Problem(HttpStatusCode.InternalServerError, """{"detail":"Storage write failed."}""")));

        harness.ViewModel.MessageDraft = "Unsent text";
        await harness.ViewModel.SendMessageCommand.ExecuteAsync(null);

        harness.ViewModel.MessageDraft.ShouldBe("Unsent text", "Failed send must restore trimmed draft.");
        harness.ViewModel.SelectedChat!.Messages.ShouldBeEmpty("Failed send must not append message.");
        harness.ViewModel.StatusBanner.ShouldBe("Storage write failed.", "Server error should surface in status banner.");
        harness.ViewModel.StatusBannerSeverity.ShouldBe(InfoBarSeverity.Error, "Failed send should raise an Error banner.");
    }

    [Fact]
    public async Task SaveEditMessageCommand_EncryptsUpdatedTextMarksEditedAndUpdatesPreview()
    {
        var msgId = Guid.NewGuid();
        string? capturedEditedCiphertext = null;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(HttpMethod.Put, ApiRoutes.Messages.ById(msgId), async (req, ct) =>
            {
                var body = (await TestHttp.ReadJsonAsync<EditMessageRequest>(req, ct))!;
                capturedEditedCiphertext = body.NewContent;
                return TestHttp.Empty(HttpStatusCode.NoContent);
            }));

        var msg = new MessageItemViewModel(
            msgId, harness.UserId, "You", "Original text", DateTime.UtcNow, isMine: true, isEdited: false, isDeleted: false);
        harness.ViewModel.SelectedChat!.Messages.Add(msg);
        harness.ViewModel.SelectedChat.UpdatePreviewFromMessages();

        harness.ViewModel.BeginEditMessageCommand.Execute(msg);
        msg.EditDraft = "Edited message";
        await harness.ViewModel.SaveEditMessageCommand.ExecuteAsync(msg);

        msg.IsEditing.ShouldBeFalse("Saving edit should exit edit mode.");
        msg.IsEdited.ShouldBeTrue("Message should be marked edited.");
        msg.Text.ShouldBe("Edited message", "Message bubble should display updated text.");
        harness.ViewModel.SelectedChat.LastMessagePreview.ShouldBe("You: Edited message", "Chat preview should update with edited text.");
        capturedEditedCiphertext.ShouldNotBeNull("API should receive updated ciphertext.");
        harness.DecryptForPeer(capturedEditedCiphertext).ShouldBe("Edited message", "Peer must decrypt edited payload.");
    }

    [Fact]
    public async Task BeginEditMessageCommand_OnPeerMessage_DoesNotEnterEditMode()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        var peerMsg = new MessageItemViewModel(
            Guid.NewGuid(), harness.PeerId, "Alice", "Peer text", DateTime.UtcNow, isMine: false, isEdited: false, isDeleted: false);

        harness.ViewModel.BeginEditMessageCommand.Execute(peerMsg);

        peerMsg.IsEditing.ShouldBeFalse();
    }

    [Fact]
    public async Task SaveEditMessageCommand_WhenServerFails_KeepsEditModeAndShowsErrorBanner()
    {
        var msgId = Guid.NewGuid();
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Put,
                ApiRoutes.Messages.ById(msgId),
                _ => TestHttp.Problem(HttpStatusCode.Forbidden, """{"detail":"Cannot edit archived message."}""")));

        var msg = new MessageItemViewModel(
            msgId, harness.UserId, "You", "Original text", DateTime.UtcNow, isMine: true, isEdited: false, isDeleted: false);
        harness.ViewModel.SelectedChat!.Messages.Add(msg);
        harness.ViewModel.BeginEditMessageCommand.Execute(msg);
        msg.EditDraft = "Attempted edit";

        await harness.ViewModel.SaveEditMessageCommand.ExecuteAsync(msg);

        msg.IsEditing.ShouldBeTrue("Failed edit should keep edit box open.");
        msg.IsEdited.ShouldBeFalse("Failed edit must not mark message edited.");
        msg.Text.ShouldBe("Original text", "Failed edit must preserve original message text.");
        harness.ViewModel.StatusBanner.ShouldBe("Cannot edit archived message.", "Server failure message should appear in banner.");
    }

    [Fact]
    public async Task DeleteMessageCommand_OnOwnMessage_MarksDeletedAndUpdatesPreview()
    {
        var msgId = Guid.NewGuid();
        var deleteCalled = false;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(HttpMethod.Delete, ApiRoutes.Messages.ById(msgId), _ =>
            {
                deleteCalled = true;
                return TestHttp.Empty(HttpStatusCode.NoContent);
            }));

        var msg = new MessageItemViewModel(
            msgId, harness.UserId, "You", "Delete me", DateTime.UtcNow, isMine: true, isEdited: false, isDeleted: false);
        harness.ViewModel.SelectedChat!.Messages.Add(msg);
        harness.ViewModel.SelectedChat.UpdatePreviewFromMessages();

        await harness.ViewModel.DeleteMessageCommand.ExecuteAsync(msg);

        deleteCalled.ShouldBeTrue("Deleting own message should call DELETE API endpoint.");
        msg.IsDeleted.ShouldBeTrue("Deleted flag should be set.");
        msg.Text.ShouldBe("Message deleted", "Deleted message text should use placeholder.");
        harness.ViewModel.SelectedChat.LastMessagePreview.ShouldBe("Message deleted", "Chat preview should show deleted placeholder.");
    }

    [Fact]
    public async Task DeleteMessageCommand_OnPeerMessage_DoesNotSendApiRequest()
    {
        var msgId = Guid.NewGuid();
        var deleteCalled = false;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(HttpMethod.Delete, ApiRoutes.Messages.ById(msgId), _ =>
            {
                deleteCalled = true;
                return TestHttp.Empty(HttpStatusCode.NoContent);
            }));

        var peerMessage = new MessageItemViewModel(
            msgId, harness.PeerId, "Alice", "Peer text", DateTime.UtcNow, isMine: false, isEdited: false, isDeleted: false);
        harness.ViewModel.SelectedChat!.Messages.Add(peerMessage);

        await harness.ViewModel.DeleteMessageCommand.ExecuteAsync(peerMessage);

        deleteCalled.ShouldBeFalse("Client guard must not send DELETE for peer-owned messages.");
        peerMessage.IsDeleted.ShouldBeFalse("Peer message must remain untouched.");
    }

    [Fact]
    public async Task LoadChatHistory_WhenCiphertextCorrupted_DisplaysDecryptFailurePlaceholder()
    {
        var msgId = Guid.NewGuid();
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Get,
                ApiRoutes.Chats.Messages(h.ChatId),
                _ => TestHttp.Json(
                    HttpStatusCode.OK,
                    new GetChatMessagesResponse(
                        [new MessageDto(msgId, h.PeerId, "not-valid-base64!!!", DateTime.UtcNow, false, false)],
                        null,
                        false))));

        harness.ViewModel.SelectedChat!.Messages.Count.ShouldBe(1, "Corrupted message should still render an entry.");
        harness.ViewModel.SelectedChat.Messages[0].Text.ShouldBe("[Unable to decrypt message]", "Corrupted payload should fall back to placeholder text.");
    }

    [Fact]
    public async Task LoadOlderMessagesCommand_WhenHasMore_PrependsOlderMessagesAndUpdatesCursor()
    {
        var olderId1 = Guid.NewGuid();
        var olderId2 = Guid.NewGuid();
        var newerId = Guid.NewGuid();
        var baseTime = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
        {
            h.Router.Map(
                HttpMethod.Get,
                ApiRoutes.Chats.Messages(h.ChatId, beforeId: null, limit: 50),
                _ => TestHttp.Json(
                    HttpStatusCode.OK,
                    new GetChatMessagesResponse(
                        [new MessageDto(newerId, h.PeerId, h.EncryptFromPeer("Latest"), baseTime.AddMinutes(10), false, false)],
                        NextBeforeId: newerId,
                        HasMore: true)));

            h.Router.Map(
                HttpMethod.Get,
                ApiRoutes.Chats.Messages(h.ChatId, beforeId: newerId, limit: 50),
                _ => TestHttp.Json(
                    HttpStatusCode.OK,
                    new GetChatMessagesResponse(
                        [
                            new MessageDto(olderId1, h.PeerId, h.EncryptFromPeer("First"), baseTime, false, false),
                            new MessageDto(olderId2, h.PeerId, h.EncryptFromPeer("Second"), baseTime.AddMinutes(5), false, false),
                        ],
                        NextBeforeId: null,
                        HasMore: false)));
        });

        await harness.ViewModel.LoadOlderMessagesCommand.ExecuteAsync(null);

        harness.ViewModel.SelectedChat!.Messages.Select(m => m.Text).ShouldBe(
            ["First", "Second", "Latest"],
            "Older page messages should prepend in chronological order before existing messages.");
        harness.ViewModel.SelectedChat.HasMore.ShouldBeFalse("HasMore should update from pagination response.");
        harness.ViewModel.SelectedChat.NextBeforeId.ShouldBeNull("NextBeforeId should clear at start of history.");
    }

    [Fact]
    public async Task SearchQuery_FiltersChatsCaseInsensitivelyAndRestoresAllWhenCleared()
    {
        var peer2 = Guid.NewGuid();
        var chat2 = Guid.NewGuid();
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Get,
                ApiRoutes.Chats.List,
                _ => TestHttp.Json(
                    HttpStatusCode.OK,
                    new[]
                    {
                        new ChatDto(h.ChatId, h.PeerId, h.PeerPublicKey, null),
                        new ChatDto(chat2, peer2, h.PeerPublicKey, null),
                    })));

        harness.ViewModel.Chats[0].DisplayName = "Alice";
        harness.ViewModel.Chats[1].DisplayName = "Bob";

        harness.ViewModel.SearchQuery = "bo";
        harness.ViewModel.FilteredChats.Select(c => c.DisplayName).ShouldBe(["Bob"], "Case-insensitive search should match 'Bob'.");

        harness.ViewModel.SearchQuery = string.Empty;
        harness.ViewModel.FilteredChats.Count.ShouldBe(2, "Clearing search query should restore all chats.");
    }

    [Fact]
    public async Task OpenChat_SelectsChatAndRaisesChatActivatedOnRepeatedSelection()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        var chat = harness.ViewModel.Chats[0];
        var activatedCount = 0;
        harness.ViewModel.ChatActivated += () => activatedCount++;

        harness.ViewModel.OpenChat(chat);
        harness.ViewModel.OpenChat(chat);

        harness.ViewModel.SelectedChat.ShouldBe(chat, "OpenChat should select clicked chat.");
        activatedCount.ShouldBe(2, "Repeated OpenChat must raise ChatActivated every time for mobile pane navigation.");
    }

    [Fact]
    public async Task SaveRenameContactCommand_PersistsAliasUpdatesPeerMessageSenderNamesAndRefilters()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        var chat = harness.ViewModel.SelectedChat!;
        chat.Messages.Add(new MessageItemViewModel(
            Guid.NewGuid(), harness.PeerId, chat.DisplayName, "Hi", DateTime.UtcNow, isMine: false, isEdited: false, isDeleted: false));
        chat.Messages.Add(new MessageItemViewModel(
            Guid.NewGuid(), harness.UserId, "You", "Hey", DateTime.UtcNow, isMine: true, isEdited: false, isDeleted: false));

        harness.ViewModel.BeginRenameContactCommand.Execute(null);
        harness.ViewModel.ContactNameDraft = "  Bob Shadow  ";
        harness.ViewModel.SaveRenameContactCommand.Execute(null);

        chat.DisplayName.ShouldBe("Bob Shadow", "Contact name should be trimmed and applied.");
        harness.ViewModel.IsRenamingContact.ShouldBeFalse("Saving should close rename editor.");
        chat.Messages[0].SenderName.ShouldBe("Bob Shadow", "Peer message sender label should update.");
        chat.Messages[1].SenderName.ShouldBe("You", "Own message sender label should stay 'You'.");
        harness.Store.GetContactName(harness.PeerId).ShouldBe("Bob Shadow", "Alias should persist in local store.");
    }

    [Fact]
    public async Task AcceptInviteCommand_ExtractsCodeFromUriAddsChatAndClosesInvitePanel()
    {
        var invitedChatId = Guid.NewGuid();
        var invitedPeerId = Guid.NewGuid();
        string? capturedCode = null;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
        {
            h.Router.Map(HttpMethod.Post, ApiRoutes.Invites.Accept, async (req, ct) =>
            {
                var body = (await TestHttp.ReadJsonAsync<AcceptChatInviteRequest>(req, ct))!;
                capturedCode = body.Code;
                return TestHttp.Json(HttpStatusCode.OK, new AcceptChatInviteResponse(invitedChatId, invitedPeerId, h.PeerPublicKey));
            });
            h.Router.Map(HttpMethod.Put, ApiRoutes.Chats.KeyExchange(invitedChatId), _ => TestHttp.Empty(HttpStatusCode.NoContent));
        });

        harness.ViewModel.IsInvitePanelOpen = true;
        harness.ViewModel.AcceptInviteInput = "uchat://invite/chat/DIRECT99";
        await harness.ViewModel.AcceptInviteCommand.ExecuteAsync(null);

        capturedCode.ShouldBe("DIRECT99", "Bare invite code should be extracted from URI.");
        harness.ViewModel.Chats.ShouldContain(c => c.ChatId == invitedChatId, "Accepted invite should add chat.");
        harness.ViewModel.SelectedChat!.ChatId.ShouldBe(invitedChatId, "Newly joined chat should become selected.");
        harness.ViewModel.IsInvitePanelOpen.ShouldBeFalse("Invite overlay should close after acceptance.");
    }

    [Fact]
    public async Task AcceptInviteCommand_WhenServerFails_KeepsPanelOpenAndShowsErrorBanner()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Invites.Accept,
                _ => TestHttp.Problem(HttpStatusCode.NotFound, """{"detail":"Invite code expired."}""")));

        harness.ViewModel.IsInvitePanelOpen = true;
        harness.ViewModel.AcceptInviteInput = "EXPIRED1";
        await harness.ViewModel.AcceptInviteCommand.ExecuteAsync(null);

        harness.ViewModel.IsInvitePanelOpen.ShouldBeTrue("Failed invite join should leave overlay open.");
        harness.ViewModel.InviteError.ShouldBe("Invite code expired.", "Failure detail should appear inside the invite modal.");
    }

    [AvaloniaFact]
    public async Task GenerateInviteCommand_RegistrationLimit_ShowsRemainingQuotaAndModalError()
    {
        var callCount = 0;
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Invites.Create,
                _ =>
                {
                    if (Interlocked.Increment(ref callCount) == 1)
                    {
                        return TestHttp.Json(
                            HttpStatusCode.Created,
                            new CreateInviteResponse(
                                Guid.NewGuid(),
                                "REG12345",
                                "uchat://invite/register/REG12345",
                                InviteType.Registration,
                                DateTime.UtcNow.AddDays(1),
                                RemainingToday: 2));
                    }

                    return TestHttp.Problem(HttpStatusCode.Conflict, """{"detail":"Daily registration invite limit reached."}""");
                }));

        harness.ViewModel.IsInvitePanelOpen = true;
        harness.ViewModel.InviteTypeIndex = 0;

        await harness.ViewModel.GenerateInviteCommand.ExecuteAsync(null);
        harness.ViewModel.InviteError.ShouldBeNull();
        harness.ViewModel.ShowRegistrationQuota.ShouldBeTrue();
        harness.ViewModel.RegistrationQuotaText.ShouldBe("Remaining registration invites today: 2");

        await harness.ViewModel.GenerateInviteCommand.ExecuteAsync(null);
        harness.ViewModel.InviteError.ShouldBe("Daily registration invite limit reached.");
        harness.ViewModel.RegistrationQuotaText.ShouldBe("Remaining registration invites today: 0");
    }

    [Fact]
    public async Task OpenInvitePanelCommand_LoadsRemainingRegistrationQuotaImmediately()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Get,
                ApiRoutes.Invites.Quota,
                _ => TestHttp.Json(HttpStatusCode.OK, new InviteQuotaResponse(3, 2))));

        harness.ViewModel.InviteTypeIndex = 0;
        harness.ViewModel.OpenInvitePanelCommand.Execute(null);

        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.RegistrationQuotaText == "Remaining registration invites today: 2",
            "invite quota to load on panel open");

        harness.ViewModel.ShowRegistrationQuota.ShouldBeTrue();
    }

    [Fact]
    public async Task ClearContactAvatarCommand_RemovesStoredManagedAvatar()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        var dummyAvatar = harness.TempDir.FilePath("temp_avatar.png");
        await File.WriteAllBytesAsync(dummyAvatar, [1, 2, 3]);
        harness.Store.SetContactAvatarPath(harness.PeerId, dummyAvatar);

        harness.ViewModel.ClearContactAvatarCommand.Execute(null);

        harness.Store.GetContactAvatarPath(harness.PeerId).ShouldBeNull("Stored avatar path should be removed.");
        harness.ViewModel.SelectedChat!.HasAvatarImage.ShouldBeFalse("Chat view model should clear loaded avatar image.");
    }

    [Fact]
    public async Task SubmitChangePasswordCommand_WhenInputsEmpty_SetsValidationMessage()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        harness.ViewModel.CurrentPasswordInput = "";
        harness.ViewModel.NewPasswordInput = "NewPass!2";

        await harness.ViewModel.SubmitChangePasswordCommand.ExecuteAsync(null);

        harness.ViewModel.PasswordChangeMessage.ShouldBe("Current and new master passwords are required.");
    }

    [Fact]
    public async Task SubmitChangePasswordCommand_WhenValid_ReEncryptsKeyAndRotatesBearerToken()
    {
        ChangePasswordRequest? capturedReq = null;
        string? tokenAfterRotation = null;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            password: "OldMaster!1",
            configureRoutes: h =>
            {
                h.Router.Map(HttpMethod.Put, ApiRoutes.Users.ChangePassword, async (req, ct) =>
                {
                    capturedReq = await TestHttp.ReadJsonAsync<ChangePasswordRequest>(req, ct);
                    return TestHttp.Json(HttpStatusCode.OK, new ChangePasswordResponse("rotated-session-token"));
                });
                h.Router.Map(HttpMethod.Post, ApiRoutes.Chats.Messages(h.ChatId), req =>
                {
                    tokenAfterRotation = req.Headers.Authorization?.Parameter;
                    return TestHttp.Json(HttpStatusCode.Created, new SendMessageResponse(Guid.NewGuid(), DateTime.UtcNow));
                });
            });

        harness.ViewModel.CurrentPasswordInput = "OldMaster!1";
        harness.ViewModel.NewPasswordInput = "NewMaster!2";
        harness.ViewModel.ConfirmNewPasswordInput = "NewMaster!2";
        await harness.ViewModel.SubmitChangePasswordCommand.ExecuteAsync(null);

        harness.ViewModel.PasswordChangeMessage.ShouldBe("Master password updated.", "Success message should be shown.");
        harness.ViewModel.CurrentPasswordInput.ShouldBeEmpty("Current password input should clear.");
        harness.ViewModel.NewPasswordInput.ShouldBeEmpty("New password input should clear.");
        harness.ViewModel.ConfirmNewPasswordInput.ShouldBeEmpty("Confirm new password input should clear.");
        harness.ViewModel.IsChangingPassword.ShouldBeFalse("Password form should collapse after update.");
        capturedReq.ShouldNotBeNull("Password change request should be transmitted.");
        capturedReq.CurrentClientAuthHash.ShouldBe(E2ECryptoService.DeriveClientAuthHash("OldMaster!1"), "Old auth hash should match.");
        capturedReq.NewClientAuthHash.ShouldBe(E2ECryptoService.DeriveClientAuthHash("NewMaster!2"), "New auth hash should match.");

        using var imported = E2ECryptoService.ImportEncryptedPrivateKey(capturedReq.NewEncryptedPrivateKey, "NewMaster!2");
        imported.ExportPublicKeyBase64().ShouldBe(harness.OwnPublicKey, "Re-encrypted key should decrypt cleanly with new password.");

        harness.ViewModel.MessageDraft = "after-rotation";
        await harness.ViewModel.SendMessageCommand.ExecuteAsync(null);
        tokenAfterRotation.ShouldBe("rotated-session-token", "API client should use rotated Bearer token immediately.");
    }

    [Fact]
    public async Task SubmitChangePasswordCommand_WhenServerFails_SetsErrorAndKeepsPreviousToken()
    {
        string? tokenAfterFailure = null;

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            password: "OldMaster!1",
            configureRoutes: h =>
            {
                h.Router.Map(
                    HttpMethod.Put,
                    ApiRoutes.Users.ChangePassword,
                    _ => TestHttp.Problem(HttpStatusCode.BadRequest, """{"detail":"Incorrect current password."}"""));
                h.Router.Map(HttpMethod.Post, ApiRoutes.Chats.Messages(h.ChatId), req =>
                {
                    tokenAfterFailure = req.Headers.Authorization?.Parameter;
                    return TestHttp.Json(HttpStatusCode.Created, new SendMessageResponse(Guid.NewGuid(), DateTime.UtcNow));
                });
            });

        harness.ViewModel.IsChangingPassword = true;
        harness.ViewModel.CurrentPasswordInput = "WrongCurrent!1";
        harness.ViewModel.NewPasswordInput = "NewMaster!2";
        harness.ViewModel.ConfirmNewPasswordInput = "NewMaster!2";
        await harness.ViewModel.SubmitChangePasswordCommand.ExecuteAsync(null);

        harness.ViewModel.PasswordChangeMessage.ShouldBe("Incorrect current password.", "Server failure message should be displayed.");
        harness.ViewModel.IsChangingPassword.ShouldBeTrue("Form should stay open on failure.");

        harness.ViewModel.MessageDraft = "still-authenticated";
        await harness.ViewModel.SendMessageCommand.ExecuteAsync(null);
        tokenAfterFailure.ShouldBe("initial-token", "Failed password change must keep existing Bearer token active.");
    }

    [AvaloniaTheory]
    [InlineData(SseConnectionState.Connecting, "Connecting to server...", InfoBarSeverity.Informational)]
    [InlineData(SseConnectionState.Reconnecting, "Connection lost. Reconnecting...", InfoBarSeverity.Warning)]
    [InlineData(SseConnectionState.Disconnected, "Disconnected from server.", InfoBarSeverity.Error)]
    public async Task ConnectionState_WhenAuthenticated_UpdatesBannerAndSeverity(
        SseConnectionState state,
        string expectedBanner,
        InfoBarSeverity expectedSeverity)
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.ConnectionState == SseConnectionState.Connecting,
            "initial SSE Connecting state");
        harness.ViewModel.ConnectionState = SseConnectionState.Connected;

        harness.ViewModel.ConnectionState = state;

        harness.ViewModel.StatusBanner.ShouldBe(expectedBanner, $"Banner text should match {state} state.");
        harness.ViewModel.StatusBannerSeverity.ShouldBe(expectedSeverity, $"Banner severity should match {state} state.");
    }

    [AvaloniaFact]
    public async Task ConnectionState_ConnectedAfterConnecting_ClearsConnectingBanner()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.ConnectionState == SseConnectionState.Connecting,
            "initial SSE Connecting state");
        harness.ViewModel.ConnectionState = SseConnectionState.Connecting;

        harness.ViewModel.ConnectionState = SseConnectionState.Connected;

        harness.ViewModel.StatusBanner.ShouldBeNull();
    }

    [AvaloniaFact]
    public async Task ConnectionState_RecoveringFromReconnecting_ShowsRestoredBannerAndSyncsNewAndEditedMessagesWithoutDuplicates()
    {
        var msg1 = Guid.NewGuid();
        var msg2 = Guid.NewGuid();
        var t1 = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var t2 = t1.AddMinutes(1);

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Get,
                ApiRoutes.Chats.Messages(h.ChatId),
                _ => TestHttp.Json(
                    HttpStatusCode.OK,
                    new GetChatMessagesResponse(
                        [new MessageDto(msg1, h.PeerId, h.EncryptFromPeer("First"), t1, IsEdited: false, IsDeleted: false)],
                        null,
                        false))));

        var chat = harness.ViewModel.SelectedChat!;
        var synced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        chat.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatItemViewModel.LastMessagePreview) &&
                chat.LastMessagePreview == "Missed while offline")
            {
                synced.TrySetResult();
            }
        };

        harness.Router.Map(
            HttpMethod.Get,
            ApiRoutes.Chats.Messages(harness.ChatId),
            _ => TestHttp.Json(
                HttpStatusCode.OK,
                new GetChatMessagesResponse(
                    [
                        new MessageDto(msg1, harness.PeerId, harness.EncryptFromPeer("Edited while offline"), t1, IsEdited: true, IsDeleted: false),
                        new MessageDto(msg2, harness.PeerId, harness.EncryptFromPeer("Missed while offline"), t2, IsEdited: false, IsDeleted: false),
                    ],
                    null,
                    false)));

        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.ConnectionState == SseConnectionState.Connecting,
            "initial SSE Connecting state");

        harness.ViewModel.ConnectionState = SseConnectionState.Reconnecting;
        harness.ViewModel.ConnectionState = SseConnectionState.Connected;

        await synced.Task.WaitAsync(TimeSpan.FromSeconds(5));

        harness.ViewModel.StatusBanner.ShouldBe("Connection restored.", "Reconnection should show recovery banner.");
        harness.ViewModel.StatusBannerSeverity.ShouldBe(InfoBarSeverity.Success, "Recovery banner should use Success severity.");
        chat.Messages.Select(m => m.MessageId).ShouldBe([msg1, msg2], "Reconnect sync must not duplicate existing messages.");
        chat.Messages[0].Text.ShouldBe("Edited while offline", "Reconnect sync should apply offline edits in place.");
        chat.Messages[0].IsEdited.ShouldBeTrue("Updated message should reflect edited state.");
    }

    [Fact]
    public async Task TryHandleBackNavigation_CompactViewport_UnwindsActiveSurfacesInPriorityOrder()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        var vm = harness.ViewModel;
        var editingMessage = new MessageItemViewModel(
            Guid.NewGuid(), harness.UserId, "You", "Hello", DateTime.UtcNow, true, false, false)
        {
            IsEditing = true,
        };
        vm.SelectedChat!.Messages.Add(editingMessage);

        vm.IsInvitePanelOpen = true;
        vm.IsSettingsOpen = true;
        vm.IsContactInfoOpen = true;
        vm.IsRenamingContact = true;
        vm.IsSidebarOpen = false;

        vm.TryHandleBackNavigation(isCompactViewport: true).ShouldBeTrue("Step 1 should handle Invite overlay.");
        vm.IsInvitePanelOpen.ShouldBeFalse("Step 1 should close Invite overlay first.");

        vm.TryHandleBackNavigation(isCompactViewport: true).ShouldBeTrue("Step 2 should handle Settings overlay.");
        vm.IsSettingsOpen.ShouldBeFalse("Step 2 should close Settings overlay second.");

        vm.TryHandleBackNavigation(isCompactViewport: true).ShouldBeTrue("Step 3 should handle contact rename.");
        vm.IsRenamingContact.ShouldBeFalse("Step 3 should cancel contact rename third.");

        vm.TryHandleBackNavigation(isCompactViewport: true).ShouldBeTrue("Step 4 should handle Contact Info panel.");
        vm.IsContactInfoOpen.ShouldBeFalse("Step 4 should close Contact Info panel fourth.");

        vm.TryHandleBackNavigation(isCompactViewport: true).ShouldBeTrue("Step 5 should handle inline message edit.");
        editingMessage.IsEditing.ShouldBeFalse("Step 5 should cancel inline message edit fifth.");

        vm.TryHandleBackNavigation(isCompactViewport: true).ShouldBeTrue("Step 6 on compact viewport should return to chat list.");
        vm.IsSidebarOpen.ShouldBeTrue("Step 6 should reopen sidebar sixth.");

        vm.TryHandleBackNavigation(isCompactViewport: true).ShouldBeFalse("Step 7 should return false when nothing remains open.");
    }

    [Fact]
    public async Task TryHandleBackNavigation_DesktopViewportWithNoOpenSurfaces_ReturnsFalseWithoutOpeningSidebar()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        harness.ViewModel.IsSidebarOpen = false;

        var handled = harness.ViewModel.TryHandleBackNavigation(isCompactViewport: false);

        handled.ShouldBeFalse("Desktop viewport should not treat Back/Esc as a sidebar opener.");
        harness.ViewModel.IsSidebarOpen.ShouldBeFalse("Sidebar visibility should stay unchanged.");
    }

    [Fact]
    public async Task LogoutCommand_ClearsSessionChatsAndBanners()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        harness.ViewModel.ConnectionState = SseConnectionState.Reconnecting;

        await harness.ViewModel.LogoutCommand.ExecuteAsync(null);

        harness.ViewModel.IsAuthenticated.ShouldBeFalse("Logout should reset authentication state.");
        harness.ViewModel.CurrentUserId.ShouldBe(Guid.Empty, "Logout should clear CurrentUserId.");
        harness.ViewModel.StatusBanner.ShouldBeNull("Logout should clear connection status banner.");
        harness.ViewModel.Chats.ShouldBeEmpty("Logout should clear loaded chats.");
        harness.ViewModel.SelectedChat.ShouldBeNull("Logout should clear SelectedChat.");
    }

    private static MainViewModelTestHarness CreateUnauthenticated(
        string? initialServerUrl = null,
        Action<LocalAccountStore>? seedStore = null) =>
        MainViewModelTestHarness.CreateUnauthenticated(initialServerUrl, seedStore);
}
