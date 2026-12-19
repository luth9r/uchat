using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using uchat.App.Services;
using uchat.Contracts;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly AttachmentPreviewLoader _previewLoader = new();
    public void AttachFile(string fileName, string contentType, byte[] data)
    {
        if (data.Length == 0)
        {
            SetStatusBanner("Cannot attach an empty file.", InfoBarSeverity.Warning);
            return;
        }

        var maxPlaintext = Math.Min(_config.MaxAttachmentBytes, AttachmentTransferService.MaxPlaintextAttachmentBytes);
        if (data.LongLength > maxPlaintext)
        {
            SetStatusBanner($"File exceeds the {_config.MaxAttachmentBytes / ProtocolLimits.BytesPerMegabyte} MB limit.", InfoBarSeverity.Warning);
            return;
        }

        var safeName = string.IsNullOrWhiteSpace(fileName) ? "attachment.bin" : Path.GetFileName(fileName);
        var safeType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType;
        PendingAttachments.Add(new PendingAttachment(safeName, safeType, data));
    }

    public void ReportAttachmentError(string message) => SetStatusBanner(message, InfoBarSeverity.Warning);

    [RelayCommand]
    private void RemovePendingAttachment(PendingAttachment? attachment)
    {
        if (attachment is not null)
        {
            PendingAttachments.Remove(attachment);
        }
    }

    [RelayCommand]
    private void ClearPendingAttachment() => PendingAttachments.Clear();

    public async Task<byte[]?> DownloadAttachmentAsync(
        MessageItemViewModel? message,
        CancellationToken ct = default)
    {
        if (_apiClient is null || SelectedChat is null || message is null || !message.AttachmentId.HasValue)
        {
            return null;
        }

        message.IsDownloadingAttachment = true;
        try
        {
            var result = await AttachmentTransferService.DownloadAndDecryptAsync(
                _apiClient,
                message.AttachmentId.Value,
                SelectedChat.SharedKey,
                ct);

            if (!result.IsSuccess || result.Value is null)
            {
                SetStatusBanner(result.ErrorMessage ?? "Failed to download attachment.", InfoBarSeverity.Error);
                return null;
            }

            return result.Value;
        }
        finally
        {
            message.IsDownloadingAttachment = false;
        }
    }

    public Task LoadAttachmentPreviewAsync(
        MessageItemViewModel? message,
        CancellationToken ct = default)
    {
        if (_apiClient is null || SelectedChat is null || message is null)
        {
            return Task.CompletedTask;
        }

        return _previewLoader.LoadPreviewAsync(_apiClient, SelectedChat.SharedKey, message, ct);
    }

    private async Task LoadChatHistoryAsync(ChatItemViewModel chat, Guid? beforeId)
    {
        if (_apiClient is null)
        {
            return;
        }

        var result = await _apiClient.GetChatMessagesAsync(chat.ChatId, beforeId, limit: _config.HistoryPageSize);
        if (!result.IsSuccess || result.Value is null)
        {
            SetStatusBanner(result.ErrorMessage, InfoBarSeverity.Error);
            return;
        }

        chat.HasLoadedInitialHistory = true;
        chat.HasMore = result.Value.HasMore;
        chat.NextBeforeId = result.Value.NextBeforeId;

        var insertIndex = 0;
        foreach (var dto in result.Value.Items)
        {
            if (chat.Messages.Any(m => m.MessageId == dto.MessageId))
            {
                continue;
            }

            var vm = CreateMessageVm(chat, dto);
            if (beforeId.HasValue)
            {
                chat.Messages.Insert(insertIndex++, vm);
            }
            else
            {
                chat.Messages.Add(vm);
            }
        }

        chat.UpdatePreviewFromMessages();
        ApplyChatFilter();
        if (ReferenceEquals(chat, SelectedChat))
        {
            RefreshChatSearch();
            RefreshContactMessages();
        }
    }

    private MessageItemViewModel CreateMessageVm(ChatItemViewModel chat, MessageDto dto)
    {
        var isMine = dto.SenderId == CurrentUserId;
        var senderName = isMine ? "You" : chat.DisplayName;
        var decrypted = dto.IsDeleted ? string.Empty : TryDecrypt(dto.Content, chat.SharedKey);
        var (text, attachment, sticker, reply) = dto.IsDeleted
            ? (string.Empty, null, null, null)
            : MessagePayloadCodec.DecodeDetailed(decrypted, dto.AttachmentId);

        return new MessageItemViewModel(
            dto.MessageId,
            dto.SenderId,
            senderName,
            text,
            dto.SentAtUtc,
            isMine,
            dto.IsEdited,
            dto.IsDeleted,
            attachment?.AttachmentId,
            attachment?.FileName,
            attachment?.SizeBytes ?? 0,
            sticker,
            dto.Reactions,
            reply,
            dto.Content,
            ShowRawCiphertext);
    }

    private static string TryDecrypt(string ciphertext, byte[] sharedKey)
    {
        try
        {
            return E2ECryptoService.DecryptMessage(ciphertext, sharedKey);
        }
        catch (Exception)
        {
            return "[Unable to decrypt message]";
        }
    }

    [RelayCommand]
    private Task LoadOlderMessagesAsync()
    {
        if (SelectedChat is null || !SelectedChat.HasMore)
        {
            return Task.CompletedTask;
        }

        return LoadChatHistoryAsync(SelectedChat, SelectedChat.NextBeforeId);
    }

    [RelayCommand]
    private async Task SendMessageAsync()
    {
        if (_apiClient is null || SelectedChat is null || IsSending)
        {
            return;
        }

        var attachments = PendingAttachments.ToList();
        if (string.IsNullOrWhiteSpace(MessageDraft) && attachments.Count == 0)
        {
            return;
        }

        var chat = SelectedChat;
        var plaintext = MessageDraft.Trim();
        MessageDraft = string.Empty;
        PendingAttachments.Clear();

        IsSending = true;
        try
        {
            if (attachments.Count == 0)
            {
                await SendSingleMessageAsync(chat, plaintext, null);
                return;
            }

            for (var i = 0; i < attachments.Count; i++)
            {
                var item = attachments[i];
                var caption = i == 0 ? plaintext : string.Empty;

                var uploadResult = await AttachmentTransferService.UploadEncryptedAsync(
                    _apiClient,
                    chat.ChatId,
                    chat.SharedKey,
                    item.FileName,
                    item.ContentType,
                    item.Data);

                if (!uploadResult.IsSuccess || uploadResult.Value is null)
                {
                    SetStatusBanner(uploadResult.ErrorMessage ?? "Failed to upload attachment.", InfoBarSeverity.Error);
                    RestoreUnsentDraft(i == 0 ? plaintext : string.Empty, attachments, i);
                    return;
                }

                var sent = await SendSingleMessageAsync(chat, caption, uploadResult.Value);
                if (!sent)
                {
                    RestoreUnsentDraft(i == 0 ? plaintext : string.Empty, attachments, i);
                    return;
                }
            }
        }
        finally
        {
            IsSending = false;
        }
    }

    private void RestoreUnsentDraft(string plaintext, List<PendingAttachment> attachments, int failedIndex)
    {
        if (!string.IsNullOrEmpty(plaintext))
        {
            MessageDraft = plaintext;
        }

        for (var j = failedIndex; j < attachments.Count; j++)
        {
            PendingAttachments.Add(attachments[j]);
        }
    }

    private async Task<bool> SendSingleMessageAsync(
        ChatItemViewModel chat,
        string plaintext,
        AttachmentMetadata? uploaded)
    {
        var reply = BuildReplyMetadata();
        var payloadText = MessagePayloadCodec.Encode(plaintext, uploaded, reply);
        var encrypted = E2ECryptoService.EncryptMessage(payloadText, chat.SharedKey);
        var result = await _apiClient!.SendMessageAsync(chat.ChatId, encrypted, uploaded?.AttachmentId);
        if (!result.IsSuccess || result.Value is null)
        {
            SetStatusBanner(result.ErrorMessage, InfoBarSeverity.Error);
            if (uploaded is null && !string.IsNullOrEmpty(plaintext))
            {
                MessageDraft = plaintext;
            }

            return false;
        }

        ReplyingToMessage = null;
        if (chat.Messages.All(m => m.MessageId != result.Value.MessageId))
        {
            chat.Messages.Add(new MessageItemViewModel(
                result.Value.MessageId,
                CurrentUserId,
                "You",
                plaintext,
                result.Value.SentAtUtc,
                isMine: true,
                isEdited: false,
                isDeleted: false,
                uploaded?.AttachmentId,
                uploaded?.FileName,
                uploaded?.SizeBytes ?? 0,
                reply: reply,
                rawCiphertext: encrypted,
                showRawCiphertext: ShowRawCiphertext));
            chat.LastMessageAtUtc = result.Value.SentAtUtc;
        }

        chat.ClearUnreadSeparator();
        chat.UpdatePreviewFromMessages();
        ApplyChatFilter();
        if (ReferenceEquals(chat, SelectedChat))
        {
            RefreshChatSearch();
            RefreshContactMessages();
        }
        return true;
    }

    public int SelectedMessagesCount => SelectedChat?.Messages.Count(m => m.IsSelected) ?? 0;
    public bool IsSelectionMode => SelectedMessagesCount > 0;
    public string SelectedMessagesSummary => $"{SelectedMessagesCount} selected";
    public bool CanDeleteSelectedMessages => SelectedChat?.Messages.Any(m => m.IsSelected && m.CanModify) == true;

    [RelayCommand]
    private void ToggleMessageSelection(MessageItemViewModel? message)
    {
        if (message is null || message.IsDeleted)
        {
            return;
        }

        message.IsSelected = !message.IsSelected;
        NotifySelectionChanged();
    }

    [RelayCommand]
    private void ClearMessageSelection()
    {
        if (SelectedChat is not null)
        {
            foreach (var msg in SelectedChat.Messages)
            {
                msg.IsSelected = false;
            }
        }

        NotifySelectionChanged();
    }

    public string BuildSelectedMessagesCopyText()
    {
        if (SelectedChat is null)
        {
            return string.Empty;
        }

        var selected = SelectedChat.Messages
            .Where(m => m.IsSelected && !m.IsDeleted)
            .ToList();

        if (selected.Count == 0)
        {
            return string.Empty;
        }

        if (selected.Count == 1)
        {
            return selected[0].PreviewSummaryText;
        }

        return string.Join(
            Environment.NewLine,
            selected.Select(m => $"{m.SenderName}: {m.PreviewSummaryText}"));
    }

    [RelayCommand]
    private async Task DeleteSelectedMessagesAsync()
    {
        if (SelectedChat is null)
        {
            return;
        }

        var targets = SelectedChat.Messages
            .Where(m => m.IsSelected && m.CanModify)
            .ToList();

        ClearMessageSelection();
        foreach (var target in targets)
        {
            await DeleteMessageAsync(target);
        }
    }

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedMessagesCount));
        OnPropertyChanged(nameof(IsSelectionMode));
        OnPropertyChanged(nameof(SelectedMessagesSummary));
        OnPropertyChanged(nameof(CanDeleteSelectedMessages));
    }

    [RelayCommand]
    private void BeginReplyMessage(MessageItemViewModel? message)
    {
        if (message is null || message.IsDeleted)
        {
            return;
        }

        ReplyingToMessage = message;
    }

    [RelayCommand]
    private void CancelReplyMessage()
    {
        ReplyingToMessage = null;
    }

    private ReplyMetadata? BuildReplyMetadata() =>
        ReplyingToMessage is null
            ? null
            : new ReplyMetadata(
                ReplyingToMessage.MessageId,
                ReplyingToMessage.SenderName,
                ReplyingToMessage.PreviewSummaryText);

    [RelayCommand]
    private static void BeginEditMessage(MessageItemViewModel? message)
    {
        if (message is null || !message.CanModify)
        {
            return;
        }

        message.EditDraft = message.Text;
        message.IsEditing = true;
    }

    [RelayCommand]
    private static void CancelEditMessage(MessageItemViewModel? message)
    {
        if (message is not null)
        {
            message.IsEditing = false;
        }
    }

    [RelayCommand]
    private async Task SaveEditMessageAsync(MessageItemViewModel? message)
    {
        if (_apiClient is null || SelectedChat is null || message is null ||
            string.IsNullOrWhiteSpace(message.EditDraft))
        {
            return;
        }

        var chat = SelectedChat;
        var newPlaintext = message.EditDraft.Trim();
        var existingReply = message.HasReply
            ? new ReplyMetadata(
                message.ReplyToMessageId!.Value,
                message.ReplyToSenderName ?? "Message",
                message.ReplyToPreview ?? string.Empty)
            : null;
        var payloadText = MessagePayloadCodec.Encode(
            newPlaintext,
            message.HasAttachment
                ? new AttachmentMetadata(
                    message.AttachmentId!.Value,
                    message.AttachmentFileName ?? "attachment.bin",
                    "application/octet-stream",
                    message.AttachmentSizeBytes)
                : null,
            existingReply);

        var encrypted = E2ECryptoService.EncryptMessage(payloadText, chat.SharedKey);
        var result = await _apiClient.EditMessageAsync(message.MessageId, encrypted);
        if (!result.IsSuccess)
        {
            SetStatusBanner(result.ErrorMessage, InfoBarSeverity.Error);
            return;
        }

        message.Text = newPlaintext;
        message.IsEdited = true;
        message.IsEditing = false;
        chat.UpdatePreviewFromMessages();
        ApplyChatFilter();
        if (ReferenceEquals(chat, SelectedChat))
        {
            RefreshChatSearch();
            RefreshContactMessages();
        }
    }

    [RelayCommand]
    private async Task DeleteMessageAsync(MessageItemViewModel? message)
    {
        if (_apiClient is null || message is null || !message.CanModify)
        {
            return;
        }

        var result = await _apiClient.DeleteMessageAsync(message.MessageId);
        if (!result.IsSuccess)
        {
            SetStatusBanner(result.ErrorMessage, InfoBarSeverity.Error);
            return;
        }

        message.IsDeleted = true;
        message.IsEditing = false;
        message.Text = "Message deleted";
        SelectedChat?.UpdatePreviewFromMessages();
        RefreshChatSearch();
        RefreshContactMessages();
    }
}
