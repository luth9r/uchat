using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using uchat.App.Services;
using uchat.Contracts;

namespace uchat.App.ViewModels;

public sealed partial class MessageItemViewModel : ObservableObject
{
    private static readonly IBrush MineBubbleBrush = new ImmutableSolidColorBrush(Color.Parse("#213847"));
    private static readonly IBrush PeerBubbleBrush = new ImmutableSolidColorBrush(Color.Parse("#2C2C2C"));
    private static readonly IBrush MineBorderBrush = new ImmutableSolidColorBrush(Color.Parse("#4560CDFF"));
    private static readonly IBrush PeerBorderBrush = new ImmutableSolidColorBrush(Color.Parse("#16FFFFFF"));
    private static readonly IBrush HighlightBorderBrush = new ImmutableSolidColorBrush(Color.Parse("#FFFFD166"));
    private static readonly IBrush HighlightBubbleBrush = new ImmutableSolidColorBrush(Color.Parse("#38FFD166"));

    public MessageItemViewModel(
        Guid messageId,
        Guid senderId,
        string senderName,
        string text,
        DateTime sentAtUtc,
        bool isMine,
        bool isEdited,
        bool isDeleted,
        Guid? attachmentId = null,
        string? attachmentFileName = null,
        long attachmentSizeBytes = 0,
        StickerMetadata? sticker = null,
        IEnumerable<MessageReactionDto>? reactions = null,
        ReplyMetadata? reply = null,
        string? rawCiphertext = null,
        bool showRawCiphertext = false)
    {
        MessageId = messageId;
        SenderId = senderId;
        _senderName = senderName;
        _text = isDeleted ? "Message deleted" : text;
        SentAtLocal = DateTime.SpecifyKind(sentAtUtc, DateTimeKind.Utc).ToLocalTime();
        IsMine = isMine;
        _isEdited = isEdited;
        _isDeleted = isDeleted;
        _attachmentId = isDeleted ? null : attachmentId;
        _attachmentFileName = isDeleted ? null : attachmentFileName;
        _attachmentSizeBytes = isDeleted ? 0 : attachmentSizeBytes;
        _stickerEmoji = isDeleted ? null : sticker?.Emoji;
        _stickerLabel = isDeleted ? null : sticker?.Label;
        _rawCiphertext = isDeleted ? null : rawCiphertext;
        _showRawCiphertext = showRawCiphertext;
        ReplyToMessageId = isDeleted ? null : reply?.MessageId;
        ReplyToSenderName = isDeleted ? null : reply?.SenderName;
        ReplyToPreview = isDeleted ? null : reply?.PreviewText;
        SetReactions(isDeleted ? null : reactions);
    }

    public Guid MessageId { get; }
    public Guid SenderId { get; }
    public DateTime SentAtLocal { get; }
    public bool IsMine { get; }
    public Guid? ReplyToMessageId { get; }
    public string? ReplyToSenderName { get; }
    public string? ReplyToPreview { get; }
    public bool HasReply => !IsDeleted && ReplyToMessageId.HasValue;

    public string TimeText
    {
        get
        {
            var today = DateTime.Now.Date;
            var localDate = SentAtLocal.Date;
            var time = SentAtLocal.ToString("HH:mm", CultureInfo.CurrentCulture);

            if (localDate == today)
            {
                return time;
            }

            if (localDate == today.AddDays(-1))
            {
                return $"Yesterday {time}";
            }

            return $"{SentAtLocal.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture)} {time}";
        }
    }

    public string ExactTimeText =>
        SentAtLocal.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture);

    [ObservableProperty]
    private string _senderName;

    [ObservableProperty]
    private string _text;

    [ObservableProperty]
    private bool _isEdited;

    [ObservableProperty]
    private string? _rawCiphertext;

    [ObservableProperty]
    private bool _showRawCiphertext;

    public bool HasRawCiphertext => !IsDeleted && !string.IsNullOrWhiteSpace(RawCiphertext);
    public bool ShowCiphertextXRay => ShowRawCiphertext && HasRawCiphertext;

    public string CiphertextWireSummary
    {
        get
        {
            if (string.IsNullOrWhiteSpace(RawCiphertext))
            {
                return string.Empty;
            }

            var (nonceHex, tagHex, _, totalBytes) = E2ECryptoService.InspectWirePayload(RawCiphertext);
            var preview = RawCiphertext.Length > 72
                ? $"{RawCiphertext[..72]}…"
                : RawCiphertext;
            return $"Nonce: {nonceHex} · Tag: {tagHex[..Math.Min(12, tagHex.Length)]}… ({totalBytes} B)\nWire: {preview}";
        }
    }

    [ObservableProperty]
    private bool _isDeleted;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private string _editDraft = string.Empty;

    [ObservableProperty]
    private Guid? _attachmentId;

    [ObservableProperty]
    private string? _attachmentFileName;

    [ObservableProperty]
    private long _attachmentSizeBytes;

    [ObservableProperty]
    private bool _isDownloadingAttachment;

    [ObservableProperty]
    private Bitmap? _attachmentPreviewBitmap;

    [ObservableProperty]
    private string? _stickerEmoji;

    [ObservableProperty]
    private string? _stickerLabel;

    [ObservableProperty]
    private bool _isHighlighted;

    [ObservableProperty]
    private bool _showDateSeparator;

    [ObservableProperty]
    private bool _showUnreadSeparator;

    [ObservableProperty]
    private bool _isSelected;

    public string DateSeparatorText
    {
        get
        {
            var date = SentAtLocal.Date;
            var today = DateTime.Now.Date;
            if (date == today)
            {
                return "Today";
            }

            if (date == today.AddDays(-1))
            {
                return "Yesterday";
            }

            return date.Year == today.Year
                ? date.ToString("d MMM", CultureInfo.CurrentCulture)
                : date.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
        }
    }

    public ObservableCollection<ReactionBadgeViewModel> Reactions { get; } = [];
    public bool HasReactions => Reactions.Count > 0;
    public bool IsSticker => !IsDeleted && !string.IsNullOrWhiteSpace(StickerEmoji);

    public bool IsImageAttachment
    {
        get
        {
            if (IsDeleted || !AttachmentId.HasValue || string.IsNullOrWhiteSpace(AttachmentFileName))
            {
                return false;
            }

            var ext = Path.GetExtension(AttachmentFileName).ToLowerInvariant();
            return ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".gif" or ".bmp";
        }
    }

    public bool IsGifAttachment =>
        IsImageAttachment &&
        string.Equals(Path.GetExtension(AttachmentFileName), ".gif", StringComparison.OrdinalIgnoreCase);

    public bool IsPhotoAttachment => IsImageAttachment && !IsGifAttachment;

    public bool IsVideoAttachment
    {
        get
        {
            if (IsDeleted || !AttachmentId.HasValue || string.IsNullOrWhiteSpace(AttachmentFileName))
            {
                return false;
            }

            var ext = Path.GetExtension(AttachmentFileName).ToLowerInvariant();
            return ext is ".mp4" or ".webm" or ".mov" or ".mkv" or ".avi";
        }
    }

    public bool IsAudioAttachment
    {
        get
        {
            if (IsDeleted || !AttachmentId.HasValue || string.IsNullOrWhiteSpace(AttachmentFileName))
            {
                return false;
            }

            var ext = Path.GetExtension(AttachmentFileName).ToLowerInvariant();
            return ext is ".mp3" or ".wav" or ".ogg" or ".flac" or ".m4a" or ".aac";
        }
    }

    public bool IsOtherFileAttachment =>
        HasAttachment && !IsImageAttachment && !IsVideoAttachment && !IsAudioAttachment;

    public bool HasAttachment => !IsDeleted && AttachmentId.HasValue;
    public bool HasAttachmentPreview => !IsDeleted && AttachmentPreviewBitmap is not null;
    public bool ShowFileCard => HasAttachment && !HasAttachmentPreview;
    public bool HasText => !string.IsNullOrWhiteSpace(Text);
    public bool CanCopyText => !IsDeleted && HasText && !IsSticker;
    public bool ShowTextBlock => IsNotEditing && !IsSticker && (IsDeleted || HasText);
    public string AttachmentSizeText => AttachmentSizeBytes > 0
        ? PendingAttachment.FormatByteSize(AttachmentSizeBytes)
        : "Encrypted file";

    public string PreviewSummaryText =>
        IsDeleted ? "Message deleted"
        : IsSticker ? $"{StickerEmoji} {StickerLabel}"
        : HasAttachment && string.IsNullOrWhiteSpace(Text) ? $"[File] {AttachmentFileName}"
        : Text;

    public bool CanModify => IsMine && !IsDeleted && !IsSticker;
    public bool IsNotEditing => !IsEditing;
    public bool ShowActions => CanModify && !IsEditing;
    public bool ShowMenuButton => !IsDeleted && !IsEditing && (CanModify || CanCopyText || HasAttachmentPreview);
    public bool CanReact => !IsDeleted && !IsEditing;
    public bool IsNotDeleted => !IsDeleted;
    public HorizontalAlignment BubbleAlignment => IsMine ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    public IBrush BubbleBackground => IsHighlighted ? HighlightBubbleBrush : (IsMine ? MineBubbleBrush : PeerBubbleBrush);
    public IBrush BubbleBorderBrush => IsHighlighted ? HighlightBorderBrush : (IsMine ? MineBorderBrush : PeerBorderBrush);
    public double TextOpacity => IsDeleted ? 0.56 : 1.0;
    public FontStyle TextFontStyle => IsDeleted ? FontStyle.Italic : FontStyle.Normal;

    public void SetReactions(IEnumerable<MessageReactionDto>? reactions)
    {
        Reactions.Clear();
        if (reactions is not null)
        {
            foreach (var r in reactions)
            {
                Reactions.Add(new ReactionBadgeViewModel(r.Emoji, r.Count, r.ReactedByCurrentUser));
            }
        }

        OnPropertyChanged(nameof(HasReactions));
    }

    partial void OnIsHighlightedChanged(bool value)
    {
        OnPropertyChanged(nameof(BubbleBackground));
        OnPropertyChanged(nameof(BubbleBorderBrush));
    }

    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasText));
        OnPropertyChanged(nameof(CanCopyText));
        OnPropertyChanged(nameof(ShowTextBlock));
        OnPropertyChanged(nameof(ShowMenuButton));
    }

    partial void OnAttachmentIdChanged(Guid? value)
    {
        OnPropertyChanged(nameof(HasAttachment));
        OnPropertyChanged(nameof(IsImageAttachment));
    }

    partial void OnAttachmentFileNameChanged(string? value) => OnPropertyChanged(nameof(IsImageAttachment));

    partial void OnAttachmentPreviewBitmapChanged(Bitmap? value)
    {
        OnPropertyChanged(nameof(HasAttachmentPreview));
        OnPropertyChanged(nameof(ShowFileCard));
        OnPropertyChanged(nameof(ShowMenuButton));
    }

    partial void OnAttachmentSizeBytesChanged(long value) => OnPropertyChanged(nameof(AttachmentSizeText));

    partial void OnIsDeletedChanged(bool value)
    {
        if (value)
        {
            AttachmentId = null;
            AttachmentFileName = null;
            AttachmentSizeBytes = 0;
            AttachmentPreviewBitmap?.Dispose();
            AttachmentPreviewBitmap = null;
            StickerEmoji = null;
            StickerLabel = null;
            RawCiphertext = null;
            SetReactions(null);
        }

        OnPropertyChanged(nameof(HasRawCiphertext));
        OnPropertyChanged(nameof(ShowCiphertextXRay));

        OnPropertyChanged(nameof(IsSticker));
        OnPropertyChanged(nameof(HasReply));
        OnPropertyChanged(nameof(HasAttachment));
        OnPropertyChanged(nameof(HasAttachmentPreview));
        OnPropertyChanged(nameof(ShowFileCard));
        OnPropertyChanged(nameof(IsImageAttachment));
        OnPropertyChanged(nameof(CanCopyText));
        OnPropertyChanged(nameof(ShowTextBlock));
        OnPropertyChanged(nameof(CanModify));
        OnPropertyChanged(nameof(ShowActions));
        OnPropertyChanged(nameof(ShowMenuButton));
        OnPropertyChanged(nameof(CanReact));
        OnPropertyChanged(nameof(IsNotDeleted));
        OnPropertyChanged(nameof(TextOpacity));
        OnPropertyChanged(nameof(TextFontStyle));
    }

    partial void OnRawCiphertextChanged(string? value)
    {
        OnPropertyChanged(nameof(HasRawCiphertext));
        OnPropertyChanged(nameof(ShowCiphertextXRay));
        OnPropertyChanged(nameof(CiphertextWireSummary));
    }

    partial void OnShowRawCiphertextChanged(bool value) =>
        OnPropertyChanged(nameof(ShowCiphertextXRay));

    partial void OnIsEditingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNotEditing));
        OnPropertyChanged(nameof(ShowTextBlock));
        OnPropertyChanged(nameof(ShowActions));
        OnPropertyChanged(nameof(ShowMenuButton));
        OnPropertyChanged(nameof(CanReact));
    }
}
