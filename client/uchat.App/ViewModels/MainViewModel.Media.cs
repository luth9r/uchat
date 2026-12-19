using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using uchat.App.Services;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel
{
    public void InsertEmoji(string emoji)
    {
        if (string.IsNullOrEmpty(emoji))
        {
            return;
        }

        MessageDraft += emoji;
    }

    public async Task SendStickerAsync(StickerItem sticker)
    {
        if (_apiClient is null || SelectedChat is null || IsSending)
        {
            return;
        }

        var chat = SelectedChat;
        var reply = BuildReplyMetadata();
        IsSending = true;
        try
        {
            var payloadText = MessagePayloadCodec.EncodeSticker(sticker, reply);
            var encrypted = E2ECryptoService.EncryptMessage(payloadText, chat.SharedKey);
            var result = await _apiClient.SendMessageAsync(chat.ChatId, encrypted, attachmentId: null);
            if (!result.IsSuccess || result.Value is null)
            {
                SetStatusBanner(result.ErrorMessage, InfoBarSeverity.Error);
                return;
            }

            ReplyingToMessage = null;
            if (chat.Messages.All(m => m.MessageId != result.Value.MessageId))
            {
                chat.Messages.Add(new MessageItemViewModel(
                    result.Value.MessageId,
                    CurrentUserId,
                    "You",
                    $"{sticker.Emoji} {sticker.Label}",
                    result.Value.SentAtUtc,
                    isMine: true,
                    isEdited: false,
                    isDeleted: false,
                    sticker: new StickerMetadata(sticker.Id, sticker.Emoji, sticker.Label),
                    reply: reply,
                    rawCiphertext: encrypted,
                    showRawCiphertext: ShowRawCiphertext));
                chat.LastMessageAtUtc = result.Value.SentAtUtc;
            }

            chat.UpdatePreviewFromMessages();
            ApplyChatFilter();
            if (ReferenceEquals(chat, SelectedChat))
            {
                RefreshChatSearch();
                RefreshContactMessages();
            }
        }
        finally
        {
            IsSending = false;
        }
    }

    public async Task ToggleReactionAsync(MessageItemViewModel? message, string emoji)
    {
        if (_apiClient is null || message is null || message.IsDeleted || string.IsNullOrWhiteSpace(emoji))
        {
            return;
        }

        var result = await _apiClient.ToggleReactionAsync(message.MessageId, emoji);
        if (!result.IsSuccess || result.Value is null)
        {
            SetStatusBanner(result.ErrorMessage ?? "Failed to update reaction.", InfoBarSeverity.Error);
            return;
        }

        message.SetReactions(result.Value.Reactions);
    }

    [RelayCommand]
    private void OpenFullscreenImage(MessageItemViewModel? message) =>
        MediaGallery.Open(message);

    [RelayCommand]
    private void CloseFullscreenImage() =>
        MediaGallery.Close();

    public bool CanNavigatePreviousImage => MediaGallery.CanNavigatePrevious;

    public bool CanNavigateNextImage => MediaGallery.CanNavigateNext;

    [RelayCommand]
    private void PreviousFullscreenImage() =>
        MediaGallery.NavigatePrevious();

    [RelayCommand]
    private void NextFullscreenImage() =>
        MediaGallery.NavigateNext();

    [RelayCommand]
    private void ShowInChatFromFullscreen()
    {
        var target = MediaGallery.CurrentImage;
        MediaGallery.Close();
        if (target is not null)
        {
            JumpToMessage(target);
        }
    }
}
