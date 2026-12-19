using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using uchat.App.Services;
using uchat.Contracts;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel
{
    public void OpenChat(ChatItemViewModel chat)
    {
        SelectedChat = chat;
        ChatActivated?.Invoke();
    }

    [RelayCommand]
    private void TogglePinChat(ChatItemViewModel? chat)
    {
        if (chat is null)
        {
            return;
        }

        chat.IsPinned = !chat.IsPinned;
        _localStore.SetChatPinned(chat.ChatId, chat.IsPinned);
        ApplyChatFilter();
    }

    private void ApplyChatFilter()
    {
        var previousSelected = SelectedChat;
        _isFilteringChats = true;
        try
        {
            FilteredChats.Clear();
            var query = SearchQuery.Trim();
            var matching = Chats
                .Where(chat => string.IsNullOrEmpty(query) ||
                               chat.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(chat => chat.IsPinned)
                .ThenByDescending(chat => chat.LastMessageAtUtc ?? DateTime.MinValue);

            foreach (var chat in matching)
            {
                FilteredChats.Add(chat);
            }

            if (previousSelected is not null && FilteredChats.Contains(previousSelected))
            {
                SelectedChat = previousSelected;
            }
        }
        finally
        {
            _isFilteringChats = false;
        }
    }

    private async Task LoadChatsAsync()
    {
        if (_apiClient is null || _ownKeyPair is null)
        {
            return;
        }

        var result = await _apiClient.GetChatsAsync();
        if (!result.IsSuccess || result.Value is null)
        {
            SetStatusBanner(result.ErrorMessage, InfoBarSeverity.Error);
            return;
        }

        Chats.Clear();
        foreach (var dto in result.Value)
        {
            AddOrGetChat(
                dto.ChatId,
                dto.PeerUserId,
                dto.PeerPublicKey,
                dto.LastMessageAtUtc,
                dto.KeyExchangeInitiatorUserId,
                dto.KeyExchangePayload);
        }

        if (SelectedChat is null && Chats.Count > 0)
        {
            SelectedChat = Chats[0];
        }
    }

    private ChatItemViewModel AddOrGetChat(Guid chatId,
        Guid peerUserId,
        string peerPublicKey,
        DateTime? lastMessageAtUtc,
        Guid? keyExchangeInitiatorUserId = null,
        string? keyExchangePayload = null,
        byte[]? precomputedSharedKey = null)
    {
        var existing = Chats.FirstOrDefault(c => c.ChatId == chatId);
        if (existing is not null)
        {
            if (precomputedSharedKey is not null)
            {
                existing.SharedKey = precomputedSharedKey;
            }
            else if (keyExchangeInitiatorUserId.HasValue && !string.IsNullOrWhiteSpace(keyExchangePayload))
            {
                existing.SharedKey = E2ECryptoService.DeriveHybridChatKey(
                    _ownKeyPair!,
                    CurrentUserId,
                    peerPublicKey,
                    keyExchangeInitiatorUserId.Value,
                    keyExchangePayload);
            }

            return existing;
        }

        var sharedKey = precomputedSharedKey
                        ?? (keyExchangeInitiatorUserId.HasValue && !string.IsNullOrWhiteSpace(keyExchangePayload)
                            ? E2ECryptoService.DeriveHybridChatKey(
                                _ownKeyPair!,
                                CurrentUserId,
                                peerPublicKey,
                                keyExchangeInitiatorUserId.Value,
                                keyExchangePayload)
                            : E2ECryptoService.DeriveEcdhFallbackKey(_ownKeyPair!, peerPublicKey));
        var displayName = _localStore.GetContactName(peerUserId);
        var avatarPath = _localStore.GetContactAvatarPath(peerUserId);
        var vm = new ChatItemViewModel(chatId, peerUserId, peerPublicKey, sharedKey, displayName, avatarPath,
            lastMessageAtUtc)
        {
            IsPinned = _localStore.IsChatPinned(chatId),
        };
        Chats.Add(vm);
        ApplyChatFilter();
        return vm;
    }

    [RelayCommand]
    private void OpenInvitePanel()
    {
        IsSettingsOpen = false;
        InviteError = null;
        GeneratedInviteCode = null;
        GeneratedInviteUri = null;
        GeneratedQrBitmap?.Dispose();
        GeneratedQrBitmap = null;
        AcceptInviteInput = string.Empty;
        IsInvitePanelOpen = true;
        _ = LoadInviteQuotaAsync();
    }

    private async Task LoadInviteQuotaAsync()
    {
        if (_apiClient is null)
        {
            return;
        }

        var quotaResult = await _apiClient.GetInviteQuotaAsync();
        if (quotaResult.IsSuccess && quotaResult.Value is not null)
        {
            RegistrationQuotaText = $"Remaining registration invites today: {quotaResult.Value.RemainingRegistrationToday}";
        }
    }

    [RelayCommand]
    private void CloseInvitePanel() => IsInvitePanelOpen = false;

    [RelayCommand]
    private async Task GenerateInviteAsync()
    {
        if (_apiClient is null)
        {
            return;
        }

        InviteError = null;
        var type = InviteTypeIndex == 0 ? InviteType.Registration : InviteType.DirectChat;
        var result = await _apiClient.CreateInviteAsync(type);
        if (!result.IsSuccess || result.Value is null)
        {
            InviteError = result.ErrorMessage ?? "Failed to generate invite.";
            if (type == InviteType.Registration &&
                result.ErrorMessage?.Contains("limit", StringComparison.OrdinalIgnoreCase) == true)
            {
                RegistrationQuotaText = "Remaining registration invites today: 0";
            }

            return;
        }

        if (result.Value.RemainingToday.HasValue)
        {
            RegistrationQuotaText = $"Remaining registration invites today: {result.Value.RemainingToday.Value}";
        }

        GeneratedInviteCode = result.Value.Code;
        GeneratedInviteUri = result.Value.InviteUri;

        var png = QrCodeService.GeneratePng(result.Value.InviteUri);
        GeneratedQrBitmap?.Dispose();
        using var ms = new MemoryStream(png);
        GeneratedQrBitmap = new Bitmap(ms);
    }

    [RelayCommand]
    private async Task AcceptInviteAsync()
    {
        if (_apiClient is null || string.IsNullOrWhiteSpace(AcceptInviteInput))
        {
            return;
        }

        InviteError = null;
        var code = ExtractInviteCode(AcceptInviteInput);
        var result = await _apiClient.AcceptChatInviteAsync(code);
        if (!result.IsSuccess || result.Value is null)
        {
            InviteError = result.ErrorMessage ?? "Failed to accept invite.";
            return;
        }

        var (sharedKey, keyExchangePayload) = E2ECryptoService.EstablishHybridChatKey(
            _ownKeyPair!,
            result.Value.PeerPublicKey);
        var keyExchangeResult = await _apiClient.SetChatKeyExchangeAsync(result.Value.ChatId, keyExchangePayload);
        if (!keyExchangeResult.IsSuccess)
        {
            InviteError = keyExchangeResult.ErrorMessage ?? "Failed to complete chat key exchange.";
            return;
        }

        var chat = AddOrGetChat(
            result.Value.ChatId,
            result.Value.PeerUserId,
            result.Value.PeerPublicKey,
            null,
            CurrentUserId,
            keyExchangePayload,
            sharedKey);
        SelectedChat = chat;
        IsInvitePanelOpen = false;
    }

    private static string ExtractInviteCode(string raw)
    {
        var trimmed = raw.Trim();
        var slashIndex = trimmed.LastIndexOf('/');
        return slashIndex >= 0 && slashIndex < trimmed.Length - 1
            ? trimmed[(slashIndex + 1)..]
            : trimmed;
    }
}
