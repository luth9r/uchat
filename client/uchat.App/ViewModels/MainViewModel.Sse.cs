using System.Text.Json;
using Avalonia.Threading;
using FluentAvalonia.UI.Controls;
using uchat.App.Models;
using uchat.App.Services;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly DisconnectWatchdog _disconnectWatchdog = new();

    partial void OnConnectionStateChanged(SseConnectionState value)
    {
        OnPropertyChanged(nameof(ConnectionStatusLabel));
        switch (value)
        {
            case SseConnectionState.Connecting when IsAuthenticated:
                CancelDisconnectLogoutTimer();
                SetStatusBanner("Connecting to server...", InfoBarSeverity.Informational);
                break;
            case SseConnectionState.Reconnecting when IsAuthenticated:
                _wasReconnecting = true;
                SetStatusBanner("Connection lost. Reconnecting...", InfoBarSeverity.Warning);
                StartDisconnectLogoutTimer();
                break;
            case SseConnectionState.Disconnected when IsAuthenticated:
                SetStatusBanner("Disconnected from server.", InfoBarSeverity.Error);
                StartDisconnectLogoutTimer();
                break;
            case SseConnectionState.Connected when _wasReconnecting:
                CancelDisconnectLogoutTimer();
                _wasReconnecting = false;
                SetStatusBanner("Connection restored.", InfoBarSeverity.Success);
                _ = AutoDismissSuccessBannerAsync("Connection restored.");
                _ = SyncAfterReconnectAsync();
                break;
            case SseConnectionState.Connected:
                CancelDisconnectLogoutTimer();
                Banner.ClearIfMatches("Connecting to server...");
                break;
        }
    }

    private void StartDisconnectLogoutTimer() =>
        _disconnectWatchdog.Start(TimeSpan.FromSeconds(5), async () =>
        {
            if (IsAuthenticated &&
                ConnectionState is SseConnectionState.Reconnecting or SseConnectionState.Disconnected)
            {
                await ResetSessionStateAsync();
                AuthError = "Connection lost. Please sign in again.";
            }
        });

    private void CancelDisconnectLogoutTimer() => _disconnectWatchdog.Cancel();

    private async Task StartSseAsync(string baseUrl, string token)
    {
        await DisposeSseClientAsync();

        _sseClient = _sseClientFactory(baseUrl, token);
        _sseClient.ConnectionStateChanged += OnSseConnectionStateChanged;
        _sseClient.EventReceived += OnSseEventReceived;
        _sseClient.Start();
    }

    private async Task DisposeSseClientAsync()
    {
        CancelDisconnectLogoutTimer();
        if (_sseClient is not null)
        {
            _sseClient.ConnectionStateChanged -= OnSseConnectionStateChanged;
            _sseClient.EventReceived -= OnSseEventReceived;
            await _sseClient.DisposeAsync();
            _sseClient = null;
        }
    }

    private void OnSseConnectionStateChanged(SseConnectionState state) =>
        Dispatcher.UIThread.Post(() => ConnectionState = state);

    private void OnSseEventReceived(string eventType, string json) =>
        Dispatcher.UIThread.Post(() => _ = HandleSseEventAsync(eventType, json));

    private async Task HandleSseEventAsync(string eventType, string json)
    {
        if (eventType == "session.revoked")
        {
            await ResetSessionStateAsync();
            AuthError = "Session expired or signed in from another device.";
            return;
        }

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("ChatId", out var chatIdProp) ||
            !Guid.TryParse(chatIdProp.GetString(), out var chatId) ||
            !root.TryGetProperty("Payload", out var payload))
        {
            return;
        }

        switch (eventType)
        {
            case "chat.created":
                if (payload.TryGetProperty("IssuerUserId", out var issuerIdProp) &&
                    payload.TryGetProperty("ConsumerUserId", out var consumerIdProp) &&
                    payload.TryGetProperty("IssuerPublicKey", out var issuerKeyProp) &&
                    payload.TryGetProperty("ConsumerPublicKey", out var consumerKeyProp))
                {
                    var issuerId = issuerIdProp.GetGuid();
                    var consumerId = consumerIdProp.GetGuid();
                    var isIssuer = CurrentUserId == issuerId;
                    var peerId = isIssuer ? consumerId : issuerId;
                    var peerKey = isIssuer ? consumerKeyProp.GetString()! : issuerKeyProp.GetString()!;
                    AddOrGetChat(chatId, peerId, peerKey, null);
                }

                break;

            case "chat.key_updated":
                if (payload.TryGetProperty("InitiatorUserId", out var initiatorIdProp) &&
                    payload.TryGetProperty("KeyExchangePayload", out var kemPayloadProp))
                {
                    var targetChat = Chats.FirstOrDefault(c => c.ChatId == chatId);
                    var kemPayload = kemPayloadProp.GetString();
                    if (targetChat is not null && !string.IsNullOrWhiteSpace(kemPayload))
                    {
                        targetChat.SharedKey = E2ECryptoService.DeriveHybridChatKey(
                            _ownKeyPair!,
                            CurrentUserId,
                            targetChat.PeerPublicKey,
                            initiatorIdProp.GetGuid(),
                            kemPayload);
                    }
                }

                break;

            case "message.sent":
                var chat = Chats.FirstOrDefault(c => c.ChatId == chatId);
                if (chat is null)
                {
                    await LoadChatsAsync();
                    chat = Chats.FirstOrDefault(c => c.ChatId == chatId);
                }

                if (chat is not null && payload.TryGetProperty("MessageId", out var msgIdProp))
                {
                    var msgId = msgIdProp.GetGuid();
                    if (chat.Messages.All(m => m.MessageId != msgId))
                    {
                        var history = await _apiClient!.GetChatMessagesAsync(chat.ChatId, beforeId: null, limit: 20);
                        if (history.IsSuccess && history.Value is not null)
                        {
                            foreach (var dto in history.Value.Items)
                            {
                                if (chat.Messages.All(m => m.MessageId != dto.MessageId))
                                {
                                    var msgVm = CreateMessageVm(chat, dto);
                                    chat.Messages.Add(msgVm);
                                    chat.LastMessageAtUtc = dto.SentAtUtc;
                                    if (!msgVm.IsMine && !ReferenceEquals(chat, SelectedChat))
                                    {
                                        chat.RecordIncomingUnread(msgVm.MessageId);
                                    }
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
                    }
                }

                break;

            case "message.edited":
                var editedChat = Chats.FirstOrDefault(c => c.ChatId == chatId);
                if (editedChat is not null && payload.TryGetProperty("MessageId", out var editedIdProp))
                {
                    var editedId = editedIdProp.GetGuid();
                    var history = await _apiClient!.GetChatMessagesAsync(editedChat.ChatId, beforeId: null, limit: 50);
                    if (history.IsSuccess && history.Value is not null)
                    {
                        var updatedDto = history.Value.Items.FirstOrDefault(x => x.MessageId == editedId);
                        var target = editedChat.Messages.FirstOrDefault(m => m.MessageId == editedId);
                        if (updatedDto is not null && target is not null)
                        {
                            var decrypted = TryDecrypt(updatedDto.Content, editedChat.SharedKey);
                            target.Text = MessagePayloadCodec.Decode(decrypted, updatedDto.AttachmentId).Text;
                            target.IsEdited = true;
                            editedChat.UpdatePreviewFromMessages();
                            if (ReferenceEquals(editedChat, SelectedChat))
                            {
                                RefreshChatSearch();
                                RefreshContactMessages();
                            }
                        }
                    }
                }

                break;

            case "message.deleted":
                var deletedChat = Chats.FirstOrDefault(c => c.ChatId == chatId);
                if (deletedChat is not null && payload.TryGetProperty("MessageId", out var deletedIdProp))
                {
                    var target = deletedChat.Messages.FirstOrDefault(m => m.MessageId == deletedIdProp.GetGuid());
                    if (target is not null)
                    {
                        target.IsDeleted = true;
                        target.IsEditing = false;
                        target.Text = "Message deleted";
                        deletedChat.UpdatePreviewFromMessages();
                        if (ReferenceEquals(deletedChat, SelectedChat))
                        {
                            RefreshChatSearch();
                            RefreshContactMessages();
                        }
                    }
                }

                break;

            case "message.reaction_updated":
                var reactedChat = Chats.FirstOrDefault(c => c.ChatId == chatId);
                if (reactedChat is not null && payload.TryGetProperty("MessageId", out var reactedIdProp))
                {
                    var reactedId = reactedIdProp.GetGuid();
                    var history = await _apiClient!.GetChatMessagesAsync(reactedChat.ChatId, beforeId: null, limit: 50);
                    if (history.IsSuccess && history.Value is not null)
                    {
                        var updatedDto = history.Value.Items.FirstOrDefault(x => x.MessageId == reactedId);
                        var target = reactedChat.Messages.FirstOrDefault(m => m.MessageId == reactedId);
                        if (updatedDto is not null && target is not null)
                        {
                            target.SetReactions(updatedDto.Reactions);
                        }
                    }
                }

                break;
        }
    }

    private async Task SyncAfterReconnectAsync()
    {
        if (_apiClient is null)
        {
            return;
        }

        var loadedChats = Chats.Where(c => c.HasLoadedInitialHistory).ToList();
        foreach (var chat in loadedChats)
        {
            var result = await _apiClient.GetChatMessagesAsync(chat.ChatId, beforeId: null, limit: 50);
            if (!result.IsSuccess || result.Value is null)
            {
                continue;
            }

            foreach (var dto in result.Value.Items)
            {
                var existing = chat.Messages.FirstOrDefault(m => m.MessageId == dto.MessageId);
                if (existing is null)
                {
                    chat.Messages.Add(CreateMessageVm(chat, dto));
                }
                else if (dto.IsDeleted && !existing.IsDeleted)
                {
                    existing.IsDeleted = true;
                    existing.IsEditing = false;
                    existing.Text = "Message deleted";
                }
                else if (dto.IsEdited && !dto.IsDeleted)
                {
                    var decrypted = TryDecrypt(dto.Content, chat.SharedKey);
                    existing.Text = MessagePayloadCodec.Decode(decrypted, dto.AttachmentId).Text;
                    existing.IsEdited = true;
                    existing.SetReactions(dto.Reactions);
                }
                else if (!dto.IsDeleted)
                {
                    existing.SetReactions(dto.Reactions);
                }
            }

            chat.UpdatePreviewFromMessages();
            if (ReferenceEquals(chat, SelectedChat))
            {
                RefreshChatSearch();
                RefreshContactMessages();
            }
        }
    }
}
