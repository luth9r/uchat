using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using uchat.App.DependencyInjection;
using uchat.App.Services;
using uchat.App.Tests.TestSupport;
using uchat.App.ViewModels;
using uchat.App.Views;

namespace uchat.App.Tests;

public sealed class FrontendArchitectureTests
{
    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public void WorkspaceLayout_Compact_ShowsOnlyCenterWhenSidebarClosedAndChatSelected()
    {
        var result = WorkspaceLayoutCalculator.Calculate(new WorkspaceLayoutInput(
            Width: 360,
            SavedLeftWidth: 280,
            SavedRightWidth: 280,
            IsSidebarOpen: false,
            IsContactInfoOpen: false,
            HasSelectedChat: true,
            ChangedProperty: null));

        result.Left.Width.ShouldBe(new GridLength(0, GridUnitType.Pixel));
        result.Center.Width.ShouldBe(new GridLength(1, GridUnitType.Star));
        result.Right.Width.ShouldBe(new GridLength(0, GridUnitType.Pixel));
        result.LeftSplitterVisible.ShouldBeFalse();
        result.RightSplitterVisible.ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public void WorkspaceLayout_Compact_SelectingChatAutoClosesSidebar()
    {
        var result = WorkspaceLayoutCalculator.Calculate(new WorkspaceLayoutInput(
            Width: 400,
            SavedLeftWidth: 280,
            SavedRightWidth: 280,
            IsSidebarOpen: true,
            IsContactInfoOpen: false,
            HasSelectedChat: true,
            ChangedProperty: nameof(MainViewModel.SelectedChat)));

        result.NextIsSidebarOpen.ShouldBe(false);
        result.Center.Width.ShouldBe(new GridLength(1, GridUnitType.Star));
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public void WorkspaceLayout_Medium_OpeningContactInfoClosesSidebar()
    {
        var result = WorkspaceLayoutCalculator.Calculate(new WorkspaceLayoutInput(
            Width: 720,
            SavedLeftWidth: 280,
            SavedRightWidth: 280,
            IsSidebarOpen: true,
            IsContactInfoOpen: true,
            HasSelectedChat: true,
            ChangedProperty: nameof(MainViewModel.IsContactInfoOpen)));

        result.NextIsSidebarOpen.ShouldBe(false);
        result.LeftSplitterVisible.ShouldBeFalse();
        result.RightSplitterVisible.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public void WorkspaceLayout_Wide_ClampsPanelWidthsAndShowsSplitters()
    {
        var result = WorkspaceLayoutCalculator.Calculate(new WorkspaceLayoutInput(
            Width: 1280,
            SavedLeftWidth: 999,
            SavedRightWidth: 100,
            IsSidebarOpen: true,
            IsContactInfoOpen: true,
            HasSelectedChat: true,
            ChangedProperty: null));

        result.Left.Width.Value.ShouldBe(WorkspaceLayoutCalculator.MaxLeftPanelWidth);
        result.Right.Width.Value.ShouldBe(WorkspaceLayoutCalculator.MinPanelWidth);
        result.LeftSplitterVisible.ShouldBeTrue();
        result.RightSplitterVisible.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "positive")]
    public void MessageFilterService_Search_ExcludesDeletedAndMatchesFilenameCaseInsensitively()
    {
        var messages = new[]
        {
            CreateMessage("Hello world", isDeleted: false),
            CreateMessage("Deleted hello", isDeleted: true),
            CreateMessage("See attached", isDeleted: false, attachmentName: "DesignSpec.PDF"),
        };

        var textMatches = MessageFilterService.FilterBySearchQuery(messages, "hello").ToList();
        textMatches.Count.ShouldBe(1);
        textMatches[0].Text.ShouldBe("Hello world");

        var fileMatches = MessageFilterService.FilterBySearchQuery(messages, "designspec").ToList();
        fileMatches.Count.ShouldBe(1);
        fileMatches[0].AttachmentFileName.ShouldBe("DesignSpec.PDF");
    }

    [Fact]
    [Trait("Category", "positive")]
    public void MessageFilterService_ContactPanel_RespectsPeerFilterAndMediaCategoryInReverseOrder()
    {
        var olderPhoto = CreateMessage("Photo 1", isMine: false, attachmentName: "pic1.png");
        var myPhoto = CreateMessage("My photo", isMine: true, attachmentName: "pic2.jpg");
        var newerPhoto = CreateMessage("Photo 2", isMine: false, attachmentName: "pic3.webp");
        var doc = CreateMessage("Doc", isMine: false, attachmentName: "report.pdf");

        var results = MessageFilterService.FilterForContactPanel(
            [olderPhoto, myPhoto, newerPhoto, doc],
            showOnlyPeerMessages: true,
            mediaFilterIndex: (int)ContactMediaFilter.Photos).ToList();

        results.Count.ShouldBe(2);
        results[0].ShouldBe(newerPhoto);
        results[1].ShouldBe(olderPhoto);
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "smoke")]
    [Trait("Category", "configuration")]
    public async Task DependencyInjection_BuildUchatServiceProvider_ValidatesGraphAndResolvesMainViewModel()
    {
        using var tempDir = new TempDirectoryScope();
        await using var provider = AppServiceCollectionExtensions.BuildUchatServiceProvider(
            new AppStartupOptions("http://127.0.0.1:5055"),
            services =>
            {
                services.AddSingleton(_ => new LocalAccountStore(tempDir.FilePath("di-profile.json")));
            });

        var vm = provider.GetRequiredService<MainViewModel>();
        vm.ServerUrl.ShouldBe("http://127.0.0.1:5055");
        vm.CanEditServerUrl.ShouldBeFalse();
        provider.GetRequiredService<IUchatApiClientFactory>().ShouldNotBeNull();
        provider.GetRequiredService<ISseEventClientFactory>().ShouldNotBeNull();
    }

    [Fact]
    [Trait("Category", "positive")]
    public void StatusBannerViewModel_ShowClearIfMatchesAndDismiss_WorkCorrectly()
    {
        var banner = new StatusBannerViewModel();
        banner.HasMessage.ShouldBeFalse();

        banner.Show("Connecting...", FluentAvalonia.UI.Controls.InfoBarSeverity.Informational);
        banner.HasMessage.ShouldBeTrue();
        banner.Severity.ShouldBe(FluentAvalonia.UI.Controls.InfoBarSeverity.Informational);

        banner.ClearIfMatches("Other message");
        banner.HasMessage.ShouldBeTrue();

        banner.ClearIfMatches("Connecting...");
        banner.HasMessage.ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "positive")]
    public void MediaGalleryViewModel_NavigatesImagesAndTriggersPreviewLoad()
    {
        var img1 = CreateMessage("First", attachmentName: "1.png");
        var img2 = CreateMessage("Second", attachmentName: "2.png");
        var loaded = new List<MessageItemViewModel>();

        var gallery = new MediaGalleryViewModel(
            () => [img1, img2],
            msg => loaded.Add(msg));

        gallery.CurrentImage = img1;
        gallery.CanNavigatePrevious.ShouldBeFalse();
        gallery.CanNavigateNext.ShouldBeTrue();

        gallery.NavigateNext();
        gallery.CurrentImage.ShouldBe(img2);
        gallery.CanNavigatePrevious.ShouldBeTrue();
        gallery.CanNavigateNext.ShouldBeFalse();
        loaded.ShouldContain(img2);

        gallery.Close();
        gallery.CurrentImage.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public void ChatItemViewModel_UnreadCount_TracksBadgeAndCapsAt99Plus()
    {
        var chat = new ChatItemViewModel(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "pub",
            new byte[32],
            "Alice",
            avatarPath: null,
            lastMessageAtUtc: null);

        chat.HasUnread.ShouldBeFalse();
        chat.UnreadCountText.ShouldBe("0");

        chat.UnreadCount = 4;
        chat.HasUnread.ShouldBeTrue();
        chat.UnreadCountText.ShouldBe("4");

        chat.UnreadCount = 120;
        chat.UnreadCountText.ShouldBe("99+");
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "configuration")]
    public async Task MainViewModel_ToggleTheme_SwitchesLabelAndFlag()
    {
        await using var harness = MainViewModelTestHarness.CreateUnauthenticated("http://127.0.0.1:5000");
        harness.ViewModel.IsLightTheme.ShouldBeFalse();
        harness.ViewModel.ThemeToggleLabel.ShouldBe("Switch to Light Theme");

        harness.ViewModel.ToggleThemeCommand.Execute(null);
        harness.ViewModel.IsLightTheme.ShouldBeTrue();
        harness.ViewModel.ThemeToggleLabel.ShouldBe("Switch to Dark Theme");

        harness.ViewModel.ToggleThemeCommand.Execute(null);
        harness.ViewModel.IsLightTheme.ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public void AvatarLoader_MissingOrNullPath_ReturnsNull()
    {
        AvatarLoader.LoadFromFile(null).ShouldBeNull();
        AvatarLoader.LoadFromFile(string.Empty).ShouldBeNull();
        AvatarLoader.LoadFromFile("/nonexistent/path/avatar.png").ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "configuration")]
    public void LocalAccountStore_Preferences_RoundTripsAcrossReload()
    {
        using var tempDir = new TempDirectoryScope();
        var path = tempDir.FilePath("prefs.json");

        var store = new LocalAccountStore(path);
        store.SavePreferences(new UserPreferences(
            IsLightTheme: true,
            SendWithEnter: false,
            AutoLoadImagePreviews: false,
            DoubleClickActionIndex: 1,
            QuickReactionEmoji: "🔥"));

        var reloaded = new LocalAccountStore(path);
        var prefs = reloaded.GetPreferences();
        prefs.IsLightTheme.ShouldBeTrue();
        prefs.SendWithEnter.ShouldBeFalse();
        prefs.AutoLoadImagePreviews.ShouldBeFalse();
        prefs.DoubleClickActionIndex.ShouldBe(1);
        prefs.QuickReactionEmoji.ShouldBe("🔥");
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "security")]
    public async Task MainViewModel_AccountId_IsMaskedByDefaultAndResetsOnSettingsClose()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        var vm = harness.ViewModel;

        vm.IsAccountIdVisible.ShouldBeFalse();
        vm.DisplayedAccountIdText.ShouldStartWith("••••••••-");

        vm.ToggleAccountIdVisibilityCommand.Execute(null);
        vm.IsAccountIdVisible.ShouldBeTrue();
        vm.DisplayedAccountIdText.ShouldBe(vm.CurrentUserIdText);

        vm.CloseSettingsCommand.Execute(null);
        vm.IsAccountIdVisible.ShouldBeFalse();
        vm.DisplayedAccountIdText.ShouldStartWith("••••••••-");
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task MainViewModel_TogglePinChat_PinsToTopAndPersists()
    {
        var secondPeerId = Guid.NewGuid();
        var secondChatId = Guid.NewGuid();
        var (secondKey, secondPub, _) = E2ECryptoService.CreateAccountKeys("SecondPeer!1");
        using (secondKey) { }

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            extraChats:
            [
                new uchat.Contracts.ChatDto(secondChatId, secondPeerId, secondPub, DateTime.UtcNow.AddHours(-2), secondPeerId, null),
            ]);

        var vm = harness.ViewModel;
        var olderChat = vm.Chats.First(c => c.ChatId == secondChatId);
        vm.FilteredChats[0].ChatId.ShouldNotBe(secondChatId);

        vm.TogglePinChatCommand.Execute(olderChat);

        olderChat.IsPinned.ShouldBeTrue();
        vm.FilteredChats[0].ChatId.ShouldBe(secondChatId);
        harness.Store.IsChatPinned(secondChatId).ShouldBeTrue();

        vm.TogglePinChatCommand.Execute(olderChat);
        olderChat.IsPinned.ShouldBeFalse();
        harness.Store.IsChatPinned(secondChatId).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public void ChatItemViewModel_DateSeparators_AppearOnlyOnDayTransitions()
    {
        var chat = new ChatItemViewModel(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "pub",
            new byte[32],
            "Alice",
            avatarPath: null,
            lastMessageAtUtc: null);

        var yesterday = DateTime.UtcNow.AddDays(-1);
        var today = DateTime.UtcNow;

        var m1 = new MessageItemViewModel(Guid.NewGuid(), Guid.NewGuid(), "Alice", "Day 1 - A", yesterday.AddMinutes(-5), false, false, false);
        var m2 = new MessageItemViewModel(Guid.NewGuid(), Guid.NewGuid(), "You", "Day 1 - B", yesterday, true, false, false);
        var m3 = new MessageItemViewModel(Guid.NewGuid(), Guid.NewGuid(), "Alice", "Day 2 - A", today, false, false, false);

        chat.Messages.Add(m1);
        chat.Messages.Add(m2);
        chat.Messages.Add(m3);

        m1.ShowDateSeparator.ShouldBeTrue();
        m1.DateSeparatorText.ShouldBe("Yesterday");
        m2.ShowDateSeparator.ShouldBeFalse();
        m3.ShowDateSeparator.ShouldBeTrue();
        m3.DateSeparatorText.ShouldBe("Today");
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task MainViewModel_SelectingChatWithUnread_MarksFirstUnreadAndRequestsScroll()
    {
        var secondPeerId = Guid.NewGuid();
        var secondChatId = Guid.NewGuid();
        var (secondKey, secondPub, _) = E2ECryptoService.CreateAccountKeys("SecondPeer!1");
        using (secondKey) { }

        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync(
            extraChats:
            [
                new uchat.Contracts.ChatDto(secondChatId, secondPeerId, secondPub, DateTime.UtcNow.AddMinutes(-10), secondPeerId, null),
            ]);

        var vm = harness.ViewModel;
        var secondChat = vm.Chats.First(c => c.ChatId == secondChatId);
        secondChat.HasLoadedInitialHistory = true;

        var readMsg = new MessageItemViewModel(Guid.NewGuid(), secondPeerId, "Bob", "Old read", DateTime.UtcNow.AddMinutes(-8), false, false, false);
        var firstUnread = new MessageItemViewModel(Guid.NewGuid(), secondPeerId, "Bob", "First unread", DateTime.UtcNow.AddMinutes(-2), false, false, false);
        var secondUnread = new MessageItemViewModel(Guid.NewGuid(), secondPeerId, "Bob", "Second unread", DateTime.UtcNow.AddMinutes(-1), false, false, false);

        secondChat.Messages.Add(readMsg);
        secondChat.Messages.Add(firstUnread);
        secondChat.RecordIncomingUnread(firstUnread.MessageId);
        secondChat.Messages.Add(secondUnread);
        secondChat.RecordIncomingUnread(secondUnread.MessageId);

        secondChat.UnreadCount.ShouldBe(2);

        MessageItemViewModel? scrolledTarget = null;
        vm.ScrollToMessageRequested += msg => scrolledTarget = msg;

        vm.SelectedChat = secondChat;

        secondChat.UnreadCount.ShouldBe(0);
        firstUnread.ShowUnreadSeparator.ShouldBeTrue();
        secondUnread.ShowUnreadSeparator.ShouldBeFalse();
        scrolledTarget.ShouldBe(firstUnread);
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task MainViewModel_MultiMessageSelection_BuildsCopyTextAndClearsOnBackNavigation()
    {
        await using var harness = await MainViewModelTestHarness.CreateAuthenticatedAsync();
        var vm = harness.ViewModel;
        var chat = vm.SelectedChat!;

        var m1 = new MessageItemViewModel(Guid.NewGuid(), harness.PeerId, "Alice", "Hello", DateTime.UtcNow.AddMinutes(-2), false, false, false);
        var m2 = new MessageItemViewModel(Guid.NewGuid(), harness.UserId, "You", "Hi there!", DateTime.UtcNow.AddMinutes(-1), true, false, false);
        chat.Messages.Add(m1);
        chat.Messages.Add(m2);

        vm.IsSelectionMode.ShouldBeFalse();

        vm.ToggleMessageSelectionCommand.Execute(m1);
        vm.IsSelectionMode.ShouldBeTrue();
        vm.SelectedMessagesCount.ShouldBe(1);
        vm.CanDeleteSelectedMessages.ShouldBeFalse();
        vm.BuildSelectedMessagesCopyText().ShouldBe("Hello");

        vm.ToggleMessageSelectionCommand.Execute(m2);
        vm.SelectedMessagesCount.ShouldBe(2);
        vm.SelectedMessagesSummary.ShouldBe("2 selected");
        vm.CanDeleteSelectedMessages.ShouldBeTrue();
        vm.BuildSelectedMessagesCopyText().ShouldBe($"Alice: Hello{Environment.NewLine}You: Hi there!");

        vm.TryHandleBackNavigation(isCompactViewport: false).ShouldBeTrue();
        vm.IsSelectionMode.ShouldBeFalse();
        m1.IsSelected.ShouldBeFalse();
        m2.IsSelected.ShouldBeFalse();
    }

    private static MessageItemViewModel CreateMessage(
        string text,
        bool isMine = false,
        bool isDeleted = false,
        string? attachmentName = null) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            isMine ? "You" : "Alice",
            text,
            DateTime.UtcNow,
            isMine: isMine,
            isEdited: false,
            isDeleted: isDeleted,
            attachmentId: attachmentName is null ? null : Guid.NewGuid(),
            attachmentFileName: attachmentName,
            attachmentSizeBytes: attachmentName is null ? 0 : 1024);
}
