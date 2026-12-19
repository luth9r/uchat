using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using uchat.App.Services;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel
{
    [ObservableProperty]
    private bool _isLightTheme;

    [ObservableProperty]
    private bool _sendWithEnter = true;

    [ObservableProperty]
    private bool _autoLoadImagePreviews = true;

    [ObservableProperty]
    private int _doubleClickActionIndex;

    [ObservableProperty]
    private string _quickReactionEmoji = "❤️";

    [ObservableProperty]
    private bool _isAccountIdVisible;

    public string DisplayedAccountIdText =>
        string.IsNullOrEmpty(CurrentUserIdText)
            ? string.Empty
            : (IsAccountIdVisible ? CurrentUserIdText : "••••••••-••••-••••-••••-••••••••••••");

    public string AccountIdEyeToolTip => IsAccountIdVisible ? "Hide Account ID" : "Show Account ID";
    public string ThemeToggleLabel => IsLightTheme ? "Switch to Dark Theme" : "Switch to Light Theme";
    public string ThemeToggleIcon => IsLightTheme ? "☾" : "☀";
    public string ConnectionStatusLabel => ConnectionState.ToString();

    partial void OnIsLightThemeChanged(bool value)
    {
        OnPropertyChanged(nameof(ThemeToggleLabel));
        OnPropertyChanged(nameof(ThemeToggleIcon));
        ApplyThemeVariant(value);
        PersistPreferences();
    }

    partial void OnSendWithEnterChanged(bool value) => PersistPreferences();
    partial void OnAutoLoadImagePreviewsChanged(bool value) => PersistPreferences();
    partial void OnDoubleClickActionIndexChanged(int value) => PersistPreferences();
    partial void OnQuickReactionEmojiChanged(string value) => PersistPreferences();

    partial void OnIsAccountIdVisibleChanged(bool value)
    {
        OnPropertyChanged(nameof(DisplayedAccountIdText));
        OnPropertyChanged(nameof(AccountIdEyeToolTip));
    }

    [RelayCommand]
    private void ToggleAccountIdVisibility() => IsAccountIdVisible = !IsAccountIdVisible;

    private static void ApplyThemeVariant(bool isLight)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        var variant = isLight ? ThemeVariant.Light : ThemeVariant.Dark;
        if (Dispatcher.UIThread.CheckAccess())
        {
            app.RequestedThemeVariant = variant;
        }
        else
        {
            Dispatcher.UIThread.Post(() => app.RequestedThemeVariant = variant);
        }
    }

    private void PersistPreferences() =>
        _localStore.SavePreferences(new UserPreferences(
            IsLightTheme,
            SendWithEnter,
            AutoLoadImagePreviews,
            DoubleClickActionIndex,
            QuickReactionEmoji));

    [RelayCommand]
    private void ToggleTheme() => IsLightTheme = !IsLightTheme;

    [RelayCommand]
    private void ToggleSidebar() => IsSidebarOpen = !IsSidebarOpen;

    [RelayCommand]
    private void ToggleContactInfo()
    {
        if (SelectedChat is not null)
        {
            IsContactInfoOpen = !IsContactInfoOpen;
        }
    }

    [RelayCommand]
    private void OpenSettings()
    {
        PasswordChangeMessage = null;
        IsAccountIdVisible = false;
        IsSettingsOpen = true;
    }

    [RelayCommand]
    private void CloseSettings()
    {
        IsAccountIdVisible = false;
        IsSettingsOpen = false;
    }

    [RelayCommand]
    private void DismissBanner() => StatusBanner = null;

    [RelayCommand]
    private void BeginRenameContact()
    {
        if (SelectedChat is null)
        {
            return;
        }

        IsContactInfoOpen = true;
        ContactNameDraft = SelectedChat.DisplayName;
        IsRenamingContact = true;
    }

    [RelayCommand]
    private void CancelRenameContact() => IsRenamingContact = false;

    [RelayCommand]
    private void SaveRenameContact()
    {
        if (SelectedChat is null)
        {
            return;
        }

        _localStore.SetContactName(SelectedChat.PeerUserId, ContactNameDraft);
        var updatedName = _localStore.GetContactName(SelectedChat.PeerUserId);
        SelectedChat.DisplayName = updatedName;

        foreach (var msg in SelectedChat.Messages.Where(m => !m.IsMine))
        {
            msg.SenderName = updatedName;
        }

        ApplyChatFilter();
        IsRenamingContact = false;
    }

    [RelayCommand]
    private void ClearContactAvatar()
    {
        if (SelectedChat is null)
        {
            return;
        }

        _localStore.SetContactAvatarPath(SelectedChat.PeerUserId, null);
        SelectedChat.LoadAvatar(null);
    }

    public async Task SetContactAvatarAsync(Stream stream,
        string? fileName,
        CancellationToken ct = default)
    {
        if (SelectedChat is null)
        {
            return;
        }

        var savedPath = await _localStore.SaveContactAvatarAsync(SelectedChat.PeerUserId, stream, fileName, ct);
        SelectedChat.LoadAvatar(savedPath);
    }

    public bool TryHandleBackNavigation(bool isCompactViewport)
    {
        if (HasFullscreenImage)
        {
            CloseFullscreenImageCommand.Execute(null);
            return true;
        }

        if (IsEncryptionDemoOpen)
        {
            CloseEncryptionDemoCommand.Execute(null);
            return true;
        }

        if (IsChatSearchOpen)
        {
            CloseChatSearchCommand.Execute(null);
            return true;
        }

        if (IsSelectionMode)
        {
            ClearMessageSelection();
            return true;
        }

        if (IsInvitePanelOpen)
        {
            CloseInvitePanel();
            return true;
        }

        if (IsSettingsOpen)
        {
            CloseSettings();
            return true;
        }

        if (IsRenamingContact)
        {
            CancelRenameContact();
            return true;
        }

        if (IsContactInfoOpen)
        {
            IsContactInfoOpen = false;
            return true;
        }

        if (SelectedChat?.Messages.FirstOrDefault(m => m.IsEditing) is { } editingMsg)
        {
            CancelEditMessage(editingMsg);
            return true;
        }

        if (isCompactViewport && IsAuthenticated && !IsSidebarOpen)
        {
            IsSidebarOpen = true;
            return true;
        }

        return false;
    }
}
