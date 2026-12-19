using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Shouldly;
using uchat.App.Controls;
using uchat.App.Tests.TestSupport;
using uchat.App.ViewModels;
using uchat.App.Views;
using uchat.Contracts;

namespace uchat.App.Tests;

[Collection("AvaloniaUi")]
public sealed class HeadlessUiTests
{
    private const double LayoutRoundingTolerance = 0.5;
    private const double MinimumExpandedChatWidth = 300;
    private const double BackdropPointOffset = 8;

    [AvaloniaFact]
    [Trait("Category", "negative")]
    [Trait("Category", "critical-path")]
    public async Task AuthView_PressingEnterInPasswordField_SubmitsAuth()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated("http://127.0.0.1:5000");
        harness.ViewModel.UserIdInput = Guid.NewGuid().ToString();
        harness.ViewModel.MasterPasswordInput = string.Empty;

        using var scope = HeadlessWindowScope.OpenDesktop(harness.ViewModel);

        var authView = scope.Window.GetVisualDescendants().OfType<AuthView>().First();
        var passwordBox = authView.GetVisualDescendants()
            .OfType<TextBox>()
            .Last(tb => tb.IsVisible);

        passwordBox.Focus();
        Dispatcher.UIThread.RunJobs();

        scope.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        harness.ViewModel.AuthError.ShouldBe("Master password is required.");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task MainView_EscapeKey_ClosesOverlaysInPriorityOrder()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        var vm = harness.ViewModel;
        vm.IsInvitePanelOpen = true;
        vm.IsSettingsOpen = true;
        vm.IsContactInfoOpen = true;

        using var scope = HeadlessWindowScope.OpenDesktop(vm);

        scope.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        vm.IsInvitePanelOpen.ShouldBeFalse("First Escape should close Invite overlay.");
        vm.IsSettingsOpen.ShouldBeTrue("Settings overlay should still be open after first Escape.");
        vm.IsContactInfoOpen.ShouldBeTrue("Contact info should still be open after first Escape.");

        scope.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        vm.IsSettingsOpen.ShouldBeFalse("Second Escape should close Settings overlay.");
        vm.IsContactInfoOpen.ShouldBeTrue("Contact info should still be open after second Escape.");

        scope.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        vm.IsContactInfoOpen.ShouldBeFalse("Third Escape should close Contact info panel.");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public async Task PhoneViewport_SettingsOverlay_FitsWithinViewportWithoutHorizontalOverflow()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        harness.ViewModel.IsSettingsOpen = true;

        using var scope = HeadlessWindowScope.OpenPhone(harness.ViewModel);

        var settingsCard = scope.Window.GetVisualDescendants()
            .OfType<SettingsOverlay>()
            .First()
            .GetVisualDescendants()
            .OfType<Border>()
            .First(b => b.Name == "ModalCard");
        var rightEdge = settingsCard.TranslatePoint(new Point(settingsCard.Bounds.Width, 0), scope.Window)!.Value.X;

        settingsCard.Bounds.Width.ShouldBeGreaterThan(0, "Settings card should be measured visibly.");
        settingsCard.Bounds.Width.ShouldBeLessThanOrEqualTo(HeadlessWindowScope.PhoneWidth, "Settings card width must not exceed phone viewport.");
        rightEdge.ShouldBeLessThanOrEqualTo(HeadlessWindowScope.PhoneWidth + LayoutRoundingTolerance, "Settings card right edge must fit inside viewport.");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public async Task PhoneViewport_InviteOverlay_FitsWithinViewportWithoutHorizontalOverflow()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        harness.ViewModel.IsInvitePanelOpen = true;

        using var scope = HeadlessWindowScope.OpenPhone(harness.ViewModel);

        var inviteCard = scope.Window.GetVisualDescendants()
            .OfType<InviteOverlay>()
            .First()
            .GetVisualDescendants()
            .OfType<Border>()
            .First(b => b.Name == "ModalCard");
        var rightEdge = inviteCard.TranslatePoint(new Point(inviteCard.Bounds.Width, 0), scope.Window)!.Value.X;

        inviteCard.Bounds.Width.ShouldBeGreaterThan(0, "Invite card should be measured visibly.");
        inviteCard.Bounds.Width.ShouldBeLessThanOrEqualTo(HeadlessWindowScope.PhoneWidth, "Invite card width must not exceed phone viewport.");
        rightEdge.ShouldBeLessThanOrEqualTo(HeadlessWindowScope.PhoneWidth + LayoutRoundingTolerance, "Invite card right edge must fit inside viewport.");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task PhoneViewport_TappingAlreadySelectedChat_OpensChatPane()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        harness.ViewModel.SelectedChat.ShouldNotBeNull("Harness must start with an auto-selected chat.");
        harness.ViewModel.IsSidebarOpen = true;

        using var scope = HeadlessWindowScope.OpenPhone(harness.ViewModel);

        var workspace = scope.Window.GetVisualDescendants().OfType<ChatWorkspaceView>().First();
        var workspaceGrid = workspace.FindControl<Grid>("WorkspaceGrid")!;
        var listBoxItem = scope.Window.GetVisualDescendants()
            .OfType<ChatSidebarControl>()
            .First()
            .GetVisualDescendants()
            .OfType<ListBoxItem>()
            .First();

        var tapCenter = listBoxItem.TranslatePoint(
            new Point(listBoxItem.Bounds.Width / 2, listBoxItem.Bounds.Height / 2),
            scope.Window)!.Value;
        scope.Window.MouseDown(tapCenter, MouseButton.Left);
        scope.Window.MouseUp(tapCenter, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        harness.ViewModel.IsSidebarOpen.ShouldBeFalse("Tapping a chat row on phone viewport should hide sidebar.");
        workspaceGrid.ColumnDefinitions[2].ActualWidth.ShouldBeGreaterThan(
            MinimumExpandedChatWidth,
            "Center chat column should expand across phone viewport.");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    public async Task MessageComposer_ShiftEnter_InsertsNewlineAndExpandsHeightUpward()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        using var scope = HeadlessWindowScope.OpenDesktop(harness.ViewModel);

        var draftBox = scope.Window.GetVisualDescendants()
            .OfType<MessageComposerControl>()
            .First()
            .FindControl<TextBox>("DraftTextBox")!;

        var initialHeight = draftBox.Bounds.Height;
        draftBox.Focus();
        Dispatcher.UIThread.RunJobs();

        scope.Window.KeyTextInput("Line 1");
        scope.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.Shift);
        scope.Window.KeyTextInput("Line 2");
        scope.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.Shift);
        scope.Window.KeyTextInput("Line 3");
        Dispatcher.UIThread.RunJobs();

        harness.ViewModel.MessageDraft.ShouldContain("\n", Case.Sensitive, "Shift+Enter should insert newline in draft.");
        draftBox.Bounds.Height.ShouldBeGreaterThan(initialHeight, "Multiline draft should grow composer height.");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task MessageComposer_EnterKey_SendsDraftAndAppendsMessage()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(configureRoutes: h =>
            h.Router.Map(
                HttpMethod.Post,
                ApiRoutes.Chats.Messages(h.ChatId),
                _ => TestHttp.Json(HttpStatusCode.Created, new SendMessageResponse(Guid.NewGuid(), DateTime.UtcNow))));

        using var scope = HeadlessWindowScope.OpenDesktop(harness.ViewModel);

        var draftBox = scope.Window.GetVisualDescendants()
            .OfType<MessageComposerControl>()
            .First()
            .FindControl<TextBox>("DraftTextBox")!;

        draftBox.Focus();
        Dispatcher.UIThread.RunJobs();

        scope.Window.KeyTextInput("Hello headless");
        scope.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);

        await UiWaitHelper.WaitUntilAsync(
            () => harness.ViewModel.SelectedChat!.Messages.Count == 1,
            "Enter key to send message");

        harness.ViewModel.MessageDraft.ShouldBeEmpty("Composer draft should clear after Enter submits.");
        harness.ViewModel.SelectedChat!.Messages[0].Text.ShouldBe("Hello headless", "Submitted message should appear in chat.");
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    public async Task SettingsOverlay_ClickingBackdropOutsideCard_ClosesSettings()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        harness.ViewModel.IsSettingsOpen = true;

        using var scope = HeadlessWindowScope.OpenDesktop(harness.ViewModel);

        var backdropCorner = new Point(BackdropPointOffset, BackdropPointOffset);
        scope.Window.MouseDown(backdropCorner, MouseButton.Left);
        scope.Window.MouseUp(backdropCorner, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        harness.ViewModel.IsSettingsOpen.ShouldBeFalse();
    }

    [AvaloniaFact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    public async Task ChatWorkspace_RendersAttachButtonAndDownloadButtonForAttachmentMessages()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        harness.ViewModel.SelectedChat!.Messages.Add(new MessageItemViewModel(
            Guid.NewGuid(),
            harness.PeerId,
            "Alice",
            "Encrypted file attached",
            DateTime.UtcNow,
            isMine: false,
            isEdited: false,
            isDeleted: false,
            attachmentId: Guid.NewGuid(),
            attachmentFileName: "spec.pdf",
            attachmentSizeBytes: 4096));

        using var scope = HeadlessWindowScope.OpenDesktop(harness.ViewModel);

        var attachButton = scope.Window.GetVisualDescendants()
            .OfType<MessageComposerControl>()
            .First()
            .FindControl<Button>("AttachButton");
        attachButton.ShouldNotBeNull("Composer should render the AttachButton.");
        attachButton.IsVisible.ShouldBeTrue();

        var downloadButton = scope.Window.GetVisualDescendants()
            .OfType<MessageBubble>()
            .First()
            .FindControl<Button>("DownloadAttachmentButton");
        downloadButton.ShouldNotBeNull("MessageBubble should contain DownloadAttachmentButton.");
        downloadButton.IsVisible.ShouldBeTrue();
    }
}
