using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using uchat.App.Services;

namespace uchat.App.ViewModels;

public sealed partial class ChatItemViewModel : ObservableObject
{
    public ChatItemViewModel(
        Guid chatId,
        Guid peerUserId,
        string peerPublicKey,
        byte[] sharedKey,
        string displayName,
        string? avatarPath,
        DateTime? lastMessageAtUtc)
    {
        ChatId = chatId;
        PeerUserId = peerUserId;
        PeerPublicKey = peerPublicKey;
        _sharedKey = sharedKey;
        _displayName = displayName;
        _lastMessageAtUtc = lastMessageAtUtc;
        AvatarBackground = Brush.Parse(LocalAccountStore.GetAvatarColorHex(peerUserId));
        LoadAvatar(avatarPath);
        Messages.CollectionChanged += (_, _) => RefreshDateSeparators();
    }

    private byte[] _sharedKey;

    public Guid ChatId { get; }
    public Guid PeerUserId { get; }
    public string PeerPublicKey { get; }

    public byte[] SharedKey
    {
        get => _sharedKey;
        set
        {
            _sharedKey = value;
            RefreshEncryptionInfo();
        }
    }
    public IBrush AvatarBackground { get; }
    public ObservableCollection<MessageItemViewModel> Messages { get; } = [];

    [ObservableProperty]
    private string _displayName;

    [ObservableProperty]
    private Bitmap? _avatarBitmap;

    [ObservableProperty]
    private DateTime? _lastMessageAtUtc;

    [ObservableProperty]
    private string _lastMessagePreview = "No messages yet";

    [ObservableProperty]
    private Guid? _nextBeforeId;

    [ObservableProperty]
    private bool _hasMore;

    [ObservableProperty]
    private int _unreadCount;

    [ObservableProperty]
    private bool _isPinned;

    public bool HasLoadedInitialHistory { get; set; }
    public Guid? FirstUnreadMessageId { get; set; }
    public string Initials => LocalAccountStore.GetInitials(DisplayName);
    public bool HasAvatarImage => AvatarBitmap is not null;
    public bool HasUnread => UnreadCount > 0;
    public string PinMenuText => IsPinned ? "Unpin Chat" : "Pin Chat";
    public string SafetyNumberHex => E2ECryptoService.ComputeSafetyNumber(SharedKey).HexCode;
    public string SafetyNumberEmojis => E2ECryptoService.ComputeSafetyNumber(SharedKey).EmojiCode;
    public string PeerKeyFingerprint => E2ECryptoService.ComputeKeyFingerprint(PeerPublicKey);

    public void RefreshEncryptionInfo()
    {
        OnPropertyChanged(nameof(SafetyNumberHex));
        OnPropertyChanged(nameof(SafetyNumberEmojis));
        OnPropertyChanged(nameof(PeerKeyFingerprint));
    }
    public string UnreadCountText => UnreadCount > 99
        ? "99+"
        : UnreadCount.ToString(CultureInfo.InvariantCulture);

    public string LastActivityText => LastMessageAtUtc.HasValue
        ? DateTime.SpecifyKind(LastMessageAtUtc.Value, DateTimeKind.Utc)
            .ToLocalTime()
            .ToString("HH:mm", CultureInfo.CurrentCulture)
        : "New";

    public void UpdatePreviewFromMessages()
    {
        if (Messages.Count == 0)
        {
            LastMessagePreview = "No messages yet";
            return;
        }

        var last = Messages[^1];
        var previewBody = last.PreviewSummaryText;
        LastMessagePreview = last.IsDeleted
            ? "Message deleted"
            : (last.IsMine ? $"You: {previewBody}" : previewBody);

        var lastUtc = last.SentAtLocal.ToUniversalTime();
        if (!LastMessageAtUtc.HasValue || lastUtc > LastMessageAtUtc.Value)
        {
            LastMessageAtUtc = lastUtc;
        }
    }

    public void LoadAvatar(string? avatarPath)
    {
        AvatarBitmap?.Dispose();
        AvatarBitmap = AvatarLoader.LoadFromFile(avatarPath);
    }

    partial void OnUnreadCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasUnread));
        OnPropertyChanged(nameof(UnreadCountText));
    }

    partial void OnIsPinnedChanged(bool value) =>
        OnPropertyChanged(nameof(PinMenuText));

    public void RefreshDateSeparators()
    {
        DateTime? previousDate = null;
        foreach (var msg in Messages)
        {
            var currentDate = msg.SentAtLocal.Date;
            msg.ShowDateSeparator = previousDate != currentDate;
            previousDate = currentDate;
        }
    }

    public void RecordIncomingUnread(Guid messageId)
    {
        if (UnreadCount == 0 && !FirstUnreadMessageId.HasValue)
        {
            FirstUnreadMessageId = messageId;
        }

        UnreadCount++;
    }

    public MessageItemViewModel? MarkFirstUnreadSeparator()
    {
        MessageItemViewModel? target = null;
        foreach (var msg in Messages)
        {
            var isFirstUnread = FirstUnreadMessageId.HasValue && msg.MessageId == FirstUnreadMessageId.Value;
            msg.ShowUnreadSeparator = isFirstUnread;
            if (isFirstUnread)
            {
                target = msg;
            }
        }

        return target;
    }

    public void ClearUnreadSeparator()
    {
        FirstUnreadMessageId = null;
        foreach (var msg in Messages)
        {
            msg.ShowUnreadSeparator = false;
        }
    }

    partial void OnDisplayNameChanged(string value)
    {
        OnPropertyChanged(nameof(Initials));
    }

    partial void OnAvatarBitmapChanged(Bitmap? value)
    {
        OnPropertyChanged(nameof(HasAvatarImage));
    }

    partial void OnLastMessageAtUtcChanged(DateTime? value)
    {
        OnPropertyChanged(nameof(LastActivityText));
    }
}
