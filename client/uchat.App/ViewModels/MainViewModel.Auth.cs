using System.Security.Cryptography;
using CommunityToolkit.Mvvm.Input;
using uchat.App.Models;
using uchat.App.Services;
using uchat.App.Services.Crypto;
using uchat.Contracts;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel
{
    [RelayCommand]
    private void ToggleAuthMode()
    {
        IsRegisterMode = !IsRegisterMode;
        ConfirmMasterPasswordInput = string.Empty;
        AuthError = null;
    }

    [RelayCommand]
    private void ToggleUserIdInput()
    {
        ShowUserIdInput = !ShowUserIdInput;
        UserIdInput = ShowUserIdInput
            ? string.Empty
            : _localStore.GetUserId()?.ToString() ?? string.Empty;
        AuthError = null;
    }

    [RelayCommand]
    private async Task SubmitAuthAsync()
    {
        AuthError = null;
        if (string.IsNullOrWhiteSpace(MasterPasswordInput))
        {
            AuthError = "Master password is required.";
            return;
        }

        if (!Uri.TryCreate(ServerUrl.Trim(), UriKind.Absolute, out _))
        {
            AuthError = "Invalid server URL.";
            return;
        }

        IsBusy = true;
        try
        {
            _apiClient?.Dispose();
            _apiClient = _apiClientFactory(ServerUrl.Trim());

            if (IsRegisterMode)
            {
                await RegisterAsync(_apiClient);
            }
            else
            {
                await LoginAsync(_apiClient);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RegisterAsync(UchatApiClient api)
    {
        var code = ExtractInviteCode(InviteCodeInput);
        if (string.IsNullOrWhiteSpace(code))
        {
            AuthError = "Invite code is required.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ConfirmMasterPasswordInput))
        {
            AuthError = "Please confirm your master password.";
            return;
        }

        if (!string.Equals(MasterPasswordInput, ConfirmMasterPasswordInput, StringComparison.Ordinal))
        {
            AuthError = "Master passwords do not match.";
            return;
        }

        var password = MasterPasswordInput;
        var clientAuthHash = E2ECryptoService.DeriveClientAuthHash(password);
        var (keyPair, publicKey, encryptedPrivateKey) = E2ECryptoService.CreateAccountKeys(password);

        var result = await api.RegisterAsync(code, clientAuthHash, publicKey, encryptedPrivateKey);
        if (!result.IsSuccess || result.Value is null)
        {
            keyPair.Dispose();
            AuthError = result.ErrorMessage ?? "Registration failed.";
            return;
        }

        await EnterSessionAsync(api, result.Value, keyPair);
    }

    private async Task LoginAsync(UchatApiClient api)
    {
        if (!Guid.TryParse(UserIdInput.Trim(), out var userId) || userId == Guid.Empty)
        {
            AuthError = "Valid Account ID (UUID) is required.";
            return;
        }

        var password = MasterPasswordInput;
        var clientAuthHash = E2ECryptoService.DeriveClientAuthHash(password);

        var result = await api.LoginAsync(userId, clientAuthHash);
        if (!result.IsSuccess || result.Value is null)
        {
            AuthError = result.ErrorMessage ?? "Login failed.";
            return;
        }

        HybridKeyPair keyPair;
        try
        {
            keyPair = E2ECryptoService.ImportEncryptedPrivateKey(result.Value.EncryptedPrivateKey, password);
        }
        catch (CryptographicException)
        {
            AuthError = "Failed to decrypt private key with this password.";
            return;
        }

        await EnterSessionAsync(api, result.Value, keyPair);
    }

    private async Task EnterSessionAsync(UchatApiClient api, AuthResponse auth, HybridKeyPair keyPair)
    {
        _ownKeyPair?.Dispose();
        _ownKeyPair = keyPair;
        _currentSessionToken = auth.SessionToken;
        _wasReconnecting = false;

        _localStore.SaveUserId(auth.UserId);
        if (CanEditServerUrl)
        {
            _localStore.SaveLastServerUrl(ServerUrl.Trim());
        }

        UserIdInput = auth.UserId.ToString();
        HasSavedUserId = true;
        ShowUserIdInput = false;
        MasterPasswordInput = string.Empty;
        ConfirmMasterPasswordInput = string.Empty;
        InviteCodeInput = string.Empty;

        CurrentUserId = auth.UserId;
        api.SetBearerToken(auth.SessionToken);
        IsAuthenticated = true;

        await LoadChatsAsync();
        await StartSseAsync(api.BaseAddress!, auth.SessionToken);
    }

    [RelayCommand]
    private void ToggleChangePassword()
    {
        IsChangingPassword = !IsChangingPassword;
        CurrentPasswordInput = string.Empty;
        NewPasswordInput = string.Empty;
        ConfirmNewPasswordInput = string.Empty;
        PasswordChangeMessage = null;
    }

    [RelayCommand]
    private async Task SubmitChangePasswordAsync()
    {
        PasswordChangeMessage = null;
        if (_apiClient is null || _ownKeyPair is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(CurrentPasswordInput) || string.IsNullOrWhiteSpace(NewPasswordInput))
        {
            PasswordChangeMessage = "Current and new master passwords are required.";
            return;
        }

        if (!string.Equals(NewPasswordInput, ConfirmNewPasswordInput, StringComparison.Ordinal))
        {
            PasswordChangeMessage = "New master passwords do not match.";
            return;
        }

        IsBusy = true;
        try
        {
            var currentHash = E2ECryptoService.DeriveClientAuthHash(CurrentPasswordInput);
            var newHash = E2ECryptoService.DeriveClientAuthHash(NewPasswordInput);

            string newEncryptedKey;
            var privateKeyBytes = _ownKeyPair.ExportPrivateKeyBytes();
            try
            {
                newEncryptedKey = E2ECryptoService.EncryptPrivateKey(privateKeyBytes, NewPasswordInput);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(privateKeyBytes);
            }

            if (_sseClient is not null)
            {
                await _sseClient.DisposeAsync();
                _sseClient = null;
            }

            var result = await _apiClient.ChangePasswordAsync(currentHash, newHash, newEncryptedKey);
            if (!result.IsSuccess || result.Value is null)
            {
                PasswordChangeMessage = result.ErrorMessage ?? "Password change failed.";
                if (!string.IsNullOrWhiteSpace(_currentSessionToken) && _apiClient.BaseAddress is not null)
                {
                    await StartSseAsync(_apiClient.BaseAddress, _currentSessionToken);
                }

                return;
            }

            _currentSessionToken = result.Value.NewSessionToken;
            _apiClient.SetBearerToken(_currentSessionToken);

            if (_apiClient.BaseAddress is not null)
            {
                await StartSseAsync(_apiClient.BaseAddress, _currentSessionToken);
            }

            CurrentPasswordInput = string.Empty;
            NewPasswordInput = string.Empty;
            ConfirmNewPasswordInput = string.Empty;
            IsChangingPassword = false;
            PasswordChangeMessage = "Master password updated.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (_apiClient is not null)
        {
            await _apiClient.LogoutAsync();
        }

        await ResetSessionStateAsync();
    }

    private async Task ResetSessionStateAsync()
    {
        await DisposeSseClientAsync();
        _previewLoader.Clear();

        _apiClient?.SetBearerToken(null);
        _ownKeyPair?.Dispose();
        _ownKeyPair = null;
        _currentSessionToken = null;
        _wasReconnecting = false;

        GeneratedQrBitmap?.Dispose();
        GeneratedQrBitmap = null;

        foreach (var chat in Chats)
        {
            chat.AvatarBitmap?.Dispose();
            foreach (var msg in chat.Messages)
            {
                msg.AttachmentPreviewBitmap?.Dispose();
                msg.AttachmentPreviewBitmap = null;
            }
        }

        IsAuthenticated = false;
        Chats.Clear();
        FilteredChats.Clear();
        SearchQuery = string.Empty;
        SelectedChat = null;
        PendingAttachments.Clear();
        CurrentUserId = Guid.Empty;
        ConnectionState = SseConnectionState.Disconnected;
        StatusBanner = null;
        IsChangingPassword = false;
        CurrentPasswordInput = string.Empty;
        NewPasswordInput = string.Empty;
        PasswordChangeMessage = null;
        IsInvitePanelOpen = false;
        InviteError = null;
        RegistrationQuotaText = null;
        IsContactInfoOpen = false;
        IsSettingsOpen = false;
    }
}
