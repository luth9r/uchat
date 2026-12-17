using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using FluentAvalonia.UI.Controls;
using uchat.App.DependencyInjection;
using uchat.App.Models;
using uchat.App.Services;
using uchat.App.Services.Crypto;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IAsyncDisposable
{
    private readonly LocalAccountStore _localStore;
    private readonly ClientConfig _config;
    private readonly Func<string, UchatApiClient> _apiClientFactory;
    private readonly Func<string, string, SseEventClient> _sseClientFactory;
    private UchatApiClient? _apiClient;
    private SseEventClient? _sseClient;
    private HybridKeyPair? _ownKeyPair;
    private string? _currentSessionToken;
    private bool _wasReconnecting;
    private bool _isFilteringChats;

    public MainViewModel()
        : this(new LocalAccountStore())
    {
    }

    public MainViewModel(
        LocalAccountStore localStore,
        ClientConfig config,
        AppStartupOptions startupOptions,
        IUchatApiClientFactory apiClientFactory,
        ISseEventClientFactory sseClientFactory)
        : this(
            localStore,
            startupOptions.InitialServerBaseUrl,
            apiClientFactory.Create,
            sseClientFactory.Create,
            config)
    {
    }

    public MainViewModel(LocalAccountStore localStore,
        string? initialServerUrl = null,
        Func<string, UchatApiClient>? apiClientFactory = null,
        Func<string, string, SseEventClient>? sseClientFactory = null,
        ClientConfig? config = null)
    {
        _localStore = localStore;
        _config = config ?? ClientConfig.Load();
        _apiClientFactory = apiClientFactory ?? (url => new UchatApiClient(url));
        _sseClientFactory = sseClientFactory ?? ((url, token) => new SseEventClient(url, token));

        _canEditServerUrl = string.IsNullOrWhiteSpace(initialServerUrl);
        _serverUrl = !string.IsNullOrWhiteSpace(initialServerUrl)
            ? initialServerUrl
            : _localStore.GetLastServerUrl() ?? _config.DefaultServerUrl;

        var savedUserId = _localStore.GetUserId();
        if (savedUserId.HasValue && savedUserId.Value != Guid.Empty)
        {
            _hasSavedUserId = true;
            _showUserIdInput = false;
            _userIdInput = savedUserId.Value.ToString();
        }
        else
        {
            _hasSavedUserId = false;
            _showUserIdInput = true;
        }

        var prefs = _localStore.GetPreferences();
        _isLightTheme = prefs.IsLightTheme;
        _sendWithEnter = prefs.SendWithEnter;
        _autoLoadImagePreviews = prefs.AutoLoadImagePreviews;
        _doubleClickActionIndex = prefs.DoubleClickActionIndex;
        _quickReactionEmoji = string.IsNullOrWhiteSpace(prefs.QuickReactionEmoji) ? "❤️" : prefs.QuickReactionEmoji;
        ApplyThemeVariant(_isLightTheme);

        PendingAttachments.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasPendingAttachment));
            OnPropertyChanged(nameof(PendingAttachmentSummary));
        };

        Banner = new StatusBannerViewModel();
        Banner.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(StatusBannerViewModel.Message))
            {
                OnPropertyChanged(nameof(StatusBanner));
            }
            else if (e.PropertyName == nameof(StatusBannerViewModel.Severity))
            {
                OnPropertyChanged(nameof(StatusBannerSeverity));
            }
            else if (e.PropertyName == nameof(StatusBannerViewModel.HasMessage))
            {
                OnPropertyChanged(nameof(HasStatusBanner));
            }
        };

        MediaGallery = new MediaGalleryViewModel(
            () => SelectedChat is null ? [] : SelectedChat.Messages.Where(m => m.IsImageAttachment).ToList(),
            msg => _ = LoadAttachmentPreviewAsync(msg));
        MediaGallery.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MediaGalleryViewModel.CurrentImage))
            {
                OnPropertyChanged(nameof(FullscreenImageMessage));
            }
            else if (e.PropertyName == nameof(MediaGalleryViewModel.HasImage))
            {
                OnPropertyChanged(nameof(HasFullscreenImage));
            }
            else if (e.PropertyName == nameof(MediaGalleryViewModel.CanNavigatePrevious))
            {
                OnPropertyChanged(nameof(CanNavigatePreviousImage));
            }
            else if (e.PropertyName == nameof(MediaGalleryViewModel.CanNavigateNext))
            {
                OnPropertyChanged(nameof(CanNavigateNextImage));
            }
        };
    }

    public StatusBannerViewModel Banner { get; }
    public MediaGalleryViewModel MediaGallery { get; }

    public ObservableCollection<ChatItemViewModel> Chats { get; } = [];
    public ObservableCollection<ChatItemViewModel> FilteredChats { get; } = [];
    public ObservableCollection<PendingAttachment> PendingAttachments { get; } = [];
    public ObservableCollection<MessageItemViewModel> ChatSearchResults { get; } = [];
    public ObservableCollection<MessageItemViewModel> ContactMessages { get; } = [];

    public event Action? ChatActivated;
    public event Action<MessageItemViewModel>? ScrollToMessageRequested;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _isChatSearchOpen;

    [ObservableProperty]
    private string _chatSearchQuery = string.Empty;

    [ObservableProperty]
    private bool _isLoadingSearchHistory;

    [ObservableProperty]
    private bool _showOnlyPeerMessages = true;

    [ObservableProperty]
    private int _contactMediaFilterIndex;

    [ObservableProperty]
    private MessageItemViewModel? _replyingToMessage;

    public MessageItemViewModel? FullscreenImageMessage
    {
        get => MediaGallery.CurrentImage;
        set => MediaGallery.CurrentImage = value;
    }

    public bool HasReplyingToMessage => ReplyingToMessage is not null;
    public bool HasFullscreenImage => MediaGallery.HasImage;

    [ObservableProperty]
    private bool _isSidebarOpen = true;

    [ObservableProperty]
    private bool _isContactInfoOpen;

    [ObservableProperty]
    private bool _isSettingsOpen;

    [ObservableProperty]
    private bool _isAuthenticated;

    [ObservableProperty]
    private bool _isRegisterMode;

    [ObservableProperty]
    private string _serverUrl;

    [ObservableProperty]
    private bool _canEditServerUrl;

    [ObservableProperty]
    private bool _hasSavedUserId;

    [ObservableProperty]
    private bool _showUserIdInput;

    [ObservableProperty]
    private string _userIdInput = string.Empty;

    [ObservableProperty]
    private string _inviteCodeInput = string.Empty;

    [ObservableProperty]
    private string _masterPasswordInput = string.Empty;

    [ObservableProperty]
    private string _confirmMasterPasswordInput = string.Empty;

    [ObservableProperty]
    private string? _authError;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private Guid _currentUserId;

    public string CurrentUserIdText => CurrentUserId == Guid.Empty ? string.Empty : CurrentUserId.ToString();

    [ObservableProperty]
    private SseConnectionState _connectionState = SseConnectionState.Disconnected;

    [ObservableProperty]
    private ChatItemViewModel? _selectedChat;

    [ObservableProperty]
    private string _messageDraft = string.Empty;

    [ObservableProperty]
    private bool _isSending;

    public bool CanSendMessage => !IsSending;
    public bool ShowSendingIndicator => IsSending;

    public bool HasPendingAttachment => PendingAttachments.Count > 0;
    public string PendingAttachmentSummary => PendingAttachments.Count switch
    {
        0 => string.Empty,
        1 => $"{PendingAttachments[0].FileName} ({PendingAttachments[0].SizeText})",
        _ => $"{PendingAttachments.Count} files ({PendingAttachment.FormatByteSize(PendingAttachments.Sum(a => a.Data.LongLength))})"
    };

    public string? StatusBanner
    {
        get => Banner.Message;
        set => Banner.Message = value;
    }

    public InfoBarSeverity StatusBannerSeverity
    {
        get => Banner.Severity;
        set => Banner.Severity = value;
    }

    public bool HasStatusBanner => Banner.HasMessage;

    [ObservableProperty]
    private bool _isInvitePanelOpen;

    [ObservableProperty]
    private int _inviteTypeIndex = 1;

    [ObservableProperty]
    private string? _generatedInviteCode;

    [ObservableProperty]
    private string? _generatedInviteUri;

    [ObservableProperty]
    private Bitmap? _generatedQrBitmap;

    [ObservableProperty]
    private string _acceptInviteInput = string.Empty;

    [ObservableProperty]
    private string? _inviteError;

    [ObservableProperty]
    private string? _registrationQuotaText;

    public bool ShowRegistrationQuota => InviteTypeIndex == 0 && !string.IsNullOrWhiteSpace(RegistrationQuotaText);

    [ObservableProperty]
    private bool _isRenamingContact;

    [ObservableProperty]
    private string _contactNameDraft = string.Empty;

    [ObservableProperty]
    private bool _isChangingPassword;

    [ObservableProperty]
    private string _currentPasswordInput = string.Empty;

    [ObservableProperty]
    private string _newPasswordInput = string.Empty;

    [ObservableProperty]
    private string _confirmNewPasswordInput = string.Empty;

    [ObservableProperty]
    private string? _passwordChangeMessage;

    partial void OnCurrentUserIdChanged(Guid value)
    {
        OnPropertyChanged(nameof(CurrentUserIdText));
        OnPropertyChanged(nameof(DisplayedAccountIdText));
    }

    partial void OnIsSendingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanSendMessage));
        OnPropertyChanged(nameof(ShowSendingIndicator));
    }

    partial void OnInviteTypeIndexChanged(int value)
    {
        InviteError = null;
        OnPropertyChanged(nameof(ShowRegistrationQuota));
    }

    partial void OnRegistrationQuotaTextChanged(string? value) =>
        OnPropertyChanged(nameof(ShowRegistrationQuota));

    partial void OnSearchQueryChanged(string value) => ApplyChatFilter();

    partial void OnChatSearchQueryChanged(string value)
    {
        RefreshChatSearch();
        if (!string.IsNullOrWhiteSpace(value) && SelectedChat is { HasMore: true })
        {
            _ = LoadRemainingHistoryForSearchAsync(SelectedChat);
        }
    }

    partial void OnIsLoadingSearchHistoryChanged(bool value) =>
        OnPropertyChanged(nameof(ChatSearchSummary));

    partial void OnIsChatSearchOpenChanged(bool value)
    {
        if (!value)
        {
            ChatSearchQuery = string.Empty;
        }
        else
        {
            RefreshChatSearch();
            if (SelectedChat is { HasMore: true })
            {
                _ = LoadRemainingHistoryForSearchAsync(SelectedChat);
            }
        }
    }

    partial void OnShowOnlyPeerMessagesChanged(bool value)
    {
        OnPropertyChanged(nameof(ContactMessagesFilterLabel));
        RefreshContactMessages();
    }

    partial void OnContactMediaFilterIndexChanged(int value) => RefreshContactMessages();

    public bool HasChatSearchResults => ChatSearchResults.Count > 0;
    public string ChatSearchSummary =>
        IsLoadingSearchHistory
            ? $"Loading history... ({ChatSearchResults.Count} matches)"
            : string.IsNullOrWhiteSpace(ChatSearchQuery)
                ? "Type to search all messages"
                : (ChatSearchResults.Count == 1 ? "1 match" : $"{ChatSearchResults.Count} matches");

    public bool HasContactMessages => ContactMessages.Count > 0;
    public string ContactMessagesFilterLabel => ShowOnlyPeerMessages ? "From contact" : "All messages";
    public string ContactMessagesSummary => ContactMessages.Count == 1
        ? "1 message"
        : $"{ContactMessages.Count} messages";

    partial void OnReplyingToMessageChanged(MessageItemViewModel? value) =>
        OnPropertyChanged(nameof(HasReplyingToMessage));

    partial void OnSelectedChatChanged(ChatItemViewModel? oldValue, ChatItemViewModel? newValue)
    {
        if (_isFilteringChats)
        {
            return;
        }

        oldValue?.ClearUnreadSeparator();
        if (oldValue is not null)
        {
            foreach (var msg in oldValue.Messages)
            {
                msg.IsSelected = false;
            }
        }
        NotifySelectionChanged();

        IsRenamingContact = false;
        ReplyingToMessage = null;
        FullscreenImageMessage = null;
        PendingAttachments.Clear();
        if (newValue is null)
        {
            IsContactInfoOpen = false;
            IsChatSearchOpen = false;
            RefreshChatSearch();
            RefreshContactMessages();
            return;
        }

        newValue.UnreadCount = 0;
        var firstUnread = newValue.MarkFirstUnreadSeparator();
        RefreshChatSearch();
        RefreshContactMessages();

        if (firstUnread is not null)
        {
            ScrollToMessageRequested?.Invoke(firstUnread);
        }

        if (!newValue.HasLoadedInitialHistory)
        {
            _ = LoadChatHistoryAsync(newValue, beforeId: null);
        }
    }

    private void SetStatusBanner(string? message, InfoBarSeverity severity = InfoBarSeverity.Error) =>
        Banner.Show(message, severity);

    private Task AutoDismissSuccessBannerAsync(string expectedMessage) =>
        Banner.AutoDismissAfterAsync(expectedMessage, TimeSpan.FromSeconds(3));

    public async ValueTask DisposeAsync()
    {
        _disconnectWatchdog.Dispose();
        await ResetSessionStateAsync();
        _apiClient?.Dispose();
        _apiClient = null;
    }
}
