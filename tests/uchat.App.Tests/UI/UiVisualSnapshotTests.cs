using Avalonia.Headless.XUnit;
using uchat.App.Services;
using uchat.App.Tests.TestSupport;
using uchat.App.ViewModels;
using uchat.Contracts;

namespace uchat.App.Tests;

[Collection("AvaloniaUi")]
[Trait("Category", "VisualSnapshot")]
public sealed class UiVisualSnapshotTests
{
    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_01_Auth_Desktop()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated("http://127.0.0.1:5000");
        harness.ViewModel.UserIdInput = Guid.Parse("11111111-2222-3333-4444-555555555555").ToString();

        using var scope = HeadlessWindowScope.OpenDesktop(harness.ViewModel);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "01-auth-desktop");
    }

    [AvaloniaFact]
    [Trait("Category", "negative")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_02_Auth_Register_Error_Phone()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated("http://127.0.0.1:5000");
        harness.ViewModel.IsRegisterMode = true;
        harness.ViewModel.AuthError = "Master password must be at least 8 characters.";

        using var scope = HeadlessWindowScope.OpenPhone(harness.ViewModel);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "02-auth-register-error-phone");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_03_ChatWorkspace_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();

        using var scope = HeadlessWindowScope.OpenDesktop(
            harness.ViewModel,
            HeadlessWindowScope.WideDesktopWidth,
            HeadlessWindowScope.WideDesktopHeight);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "03-chat-desktop");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_04_ChatWorkspace_Phone_Sidebar()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.IsSidebarOpen = true;

        using var scope = HeadlessWindowScope.OpenPhone(harness.ViewModel);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "04-chat-phone-sidebar");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_05_ChatWorkspace_Phone_Messages()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.IsSidebarOpen = false;

        using var scope = HeadlessWindowScope.OpenPhone(harness.ViewModel);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "05-chat-phone-messages");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_06_SettingsOverlay_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.IsSettingsOpen = true;

        using var scope = HeadlessWindowScope.OpenDesktop(
            harness.ViewModel,
            HeadlessWindowScope.WideDesktopWidth,
            HeadlessWindowScope.WideDesktopHeight);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "06-settings-desktop");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_07_SettingsOverlay_Phone()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.IsSettingsOpen = true;

        using var scope = HeadlessWindowScope.OpenPhone(harness.ViewModel);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "07-settings-phone");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_08_InviteOverlay_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.IsInvitePanelOpen = true;

        using var scope = HeadlessWindowScope.OpenDesktop(
            harness.ViewModel,
            HeadlessWindowScope.WideDesktopWidth,
            HeadlessWindowScope.WideDesktopHeight);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "08-invite-desktop");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_09_ContactInfoPanel_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.IsContactInfoOpen = true;

        using var scope = HeadlessWindowScope.OpenDesktop(
            harness.ViewModel,
            HeadlessWindowScope.WideDesktopWidth,
            HeadlessWindowScope.WideDesktopHeight);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "09-contact-info-desktop");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_10_ChatSearchBar_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.IsChatSearchOpen = true;
        harness.ViewModel.ChatSearchQuery = "architecture";

        using var scope = HeadlessWindowScope.OpenDesktop(
            harness.ViewModel,
            HeadlessWindowScope.WideDesktopWidth,
            HeadlessWindowScope.WideDesktopHeight);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "10-chat-search-desktop");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_11_ChatWorkspace_LightTheme_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.IsLightTheme = true;
        try
        {
            using var scope = HeadlessWindowScope.OpenDesktop(
                harness.ViewModel,
                HeadlessWindowScope.WideDesktopWidth,
                HeadlessWindowScope.WideDesktopHeight);
            UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "11-chat-light-desktop");
        }
        finally
        {
            harness.ViewModel.IsLightTheme = false;
        }
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_12_MessageSelection_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        var msgs = harness.ViewModel.SelectedChat!.Messages;
        harness.ViewModel.ToggleMessageSelectionCommand.Execute(msgs[0]);
        harness.ViewModel.ToggleMessageSelectionCommand.Execute(msgs[1]);

        using var scope = HeadlessWindowScope.OpenDesktop(
            harness.ViewModel,
            HeadlessWindowScope.WideDesktopWidth,
            HeadlessWindowScope.WideDesktopHeight);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "12-message-selection-desktop");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_13_Composer_Reply_Edit_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        var msgs = harness.ViewModel.SelectedChat!.Messages;
        harness.ViewModel.BeginReplyMessageCommand.Execute(msgs[0]);
        harness.ViewModel.BeginEditMessageCommand.Execute(msgs[1]);
        harness.ViewModel.AttachFile("screenshot-2026.png", "image/png", new byte[12_400]);

        using var scope = HeadlessWindowScope.OpenDesktop(
            harness.ViewModel,
            HeadlessWindowScope.WideDesktopWidth,
            HeadlessWindowScope.WideDesktopHeight);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "13-composer-reply-edit-desktop");
    }

    private static async Task<MainViewModelTestHarness> CreateRichChatHarnessAsync()
    {
        var secondPeerId = Guid.NewGuid();
        var secondChatId = Guid.NewGuid();
        var (secondPeerKeyPair, secondPeerPub, _) = E2ECryptoService.CreateAccountKeys("SecondPeer!1");
        using (secondPeerKeyPair) { }

        var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            extraChats:
            [
                new ChatDto(secondChatId, secondPeerId, secondPeerPub, DateTime.UtcNow.AddMinutes(-18), secondPeerId, null),
            ]);

        var secondChat = harness.ViewModel.Chats.FirstOrDefault(c => c.ChatId == secondChatId);
        if (secondChat is not null)
        {
            secondChat.LastMessagePreview = "New encrypted message";
            secondChat.UnreadCount = 3;
        }

        var chat = harness.ViewModel.SelectedChat!;
        chat.IsPinned = true;
        var now = DateTime.UtcNow;

        var firstMsgId = Guid.NewGuid();
        var firstMsg = new MessageItemViewModel(
            firstMsgId,
            harness.PeerId,
            "Alice",
            "Hey! Did you get a chance to review the new Avalonia UI architecture?",
            now.AddDays(-1).AddMinutes(-12),
            isMine: false,
            isEdited: false,
            isDeleted: false,
            rawCiphertext: E2ECryptoService.EncryptMessage(
                "Hey! Did you get a chance to review the new Avalonia UI architecture?",
                chat.SharedKey));
        firstMsg.SetReactions(
        [
            new MessageReactionDto("❤️", 2, true),
            new MessageReactionDto("🔥", 1, false),
        ]);
        chat.Messages.Add(firstMsg);

        var secondMsg = new MessageItemViewModel(
            Guid.NewGuid(),
            harness.UserId,
            "You",
            "Yes, looking at it right now. Headless Skia rendering makes visual checks super fast.",
            now.AddMinutes(-9),
            isMine: true,
            isEdited: true,
            isDeleted: false,
            reply: new ReplyMetadata(firstMsgId, "Alice", "Hey! Did you get a chance to review the new Avalonia UI architecture?"));
        secondMsg.SetReactions([new MessageReactionDto("👍", 1, false)]);
        chat.Messages.Add(secondMsg);

        chat.Messages.Add(new MessageItemViewModel(
            Guid.NewGuid(),
            harness.PeerId,
            "Alice",
            "Here is the updated design specification.",
            now.AddMinutes(-4),
            isMine: false,
            isEdited: false,
            isDeleted: false,
            attachmentId: Guid.NewGuid(),
            attachmentFileName: "uchat-ui-spec.pdf",
            attachmentSizeBytes: 248_320)
        {
            ShowUnreadSeparator = true,
        });

        harness.ViewModel.MessageDraft = "Looks clean! Ready to ship.";
        return harness;
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task Snapshot_14_EncryptionDemoAndXRay_Desktop()
    {
        await using var harness = await CreateRichChatHarnessAsync();
        harness.ViewModel.ShowRawCiphertext = true;
        harness.ViewModel.OpenEncryptionDemoCommand.Execute(null);

        using var scope = HeadlessWindowScope.OpenDesktop(
            harness.ViewModel,
            HeadlessWindowScope.WideDesktopWidth,
            HeadlessWindowScope.WideDesktopHeight);
        UiVisualInspector.VerifyAndOptionallyCapture(scope.Window, "14-encryption-demo-desktop");
    }
}
