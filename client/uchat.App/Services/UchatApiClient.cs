using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using uchat.App.Models;
using uchat.Contracts;

namespace uchat.App.Services;

public sealed class UchatApiClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;

    public UchatApiClient(string baseUrl)
        : this(new HttpClient { BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/") }, ownsHttpClient: true)
    {
    }

    public UchatApiClient(HttpClient httpClient, bool ownsHttpClient = false)
    {
        _http = httpClient;
        _ownsHttpClient = ownsHttpClient;
    }

    public string? BaseAddress => _http.BaseAddress?.ToString().TrimEnd('/');

    public void SetBaseUrl(string baseUrl)
    {
        _http.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    }

    public void SetBearerToken(string? token)
    {
        _http.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(token)
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }

    public Task<ApiResult<AuthResponse>> RegisterAsync(
        string inviteCode,
        string clientAuthHash,
        string publicKey,
        string encryptedPrivateKey,
        CancellationToken ct = default) =>
        SendAsync<AuthResponse>(
            HttpMethod.Post,
            ApiRoutes.Auth.Register,
            new RegisterRequest(inviteCode, clientAuthHash, publicKey, encryptedPrivateKey),
            ct);

    public Task<ApiResult<AuthResponse>> LoginAsync(
        Guid userId,
        string clientAuthHash,
        CancellationToken ct = default) =>
        SendAsync<AuthResponse>(
            HttpMethod.Post,
            ApiRoutes.Auth.Login,
            new LoginRequest(userId, clientAuthHash),
            ct);

    public Task<ApiResult> LogoutAsync(CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, ApiRoutes.Auth.Logout, null, ct);

    public Task<ApiResult<ChangePasswordResponse>> ChangePasswordAsync(
        string currentClientAuthHash,
        string newClientAuthHash,
        string newEncryptedPrivateKey,
        CancellationToken ct = default) =>
        SendAsync<ChangePasswordResponse>(
            HttpMethod.Put,
            ApiRoutes.Users.ChangePassword,
            new ChangePasswordRequest(currentClientAuthHash, newClientAuthHash, newEncryptedPrivateKey),
            ct);

    public Task<ApiResult<CreateInviteResponse>> CreateInviteAsync(
        InviteType type,
        int ttlMinutes = 1440,
        CancellationToken ct = default) =>
        SendAsync<CreateInviteResponse>(
            HttpMethod.Post,
            ApiRoutes.Invites.Create,
            new CreateInviteRequest(type, ttlMinutes),
            ct);

    public Task<ApiResult<AcceptChatInviteResponse>> AcceptChatInviteAsync(
        string code,
        CancellationToken ct = default) =>
        SendAsync<AcceptChatInviteResponse>(
            HttpMethod.Post,
            ApiRoutes.Invites.Accept,
            new AcceptChatInviteRequest(code),
            ct);

    public Task<ApiResult<InviteQuotaResponse>> GetInviteQuotaAsync(CancellationToken ct = default) =>
        SendAsync<InviteQuotaResponse>(HttpMethod.Get, ApiRoutes.Invites.Quota, null, ct);

    public Task<ApiResult<IReadOnlyList<ChatDto>>> GetChatsAsync(CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<ChatDto>>(HttpMethod.Get, ApiRoutes.Chats.List, null, ct);

    public Task<ApiResult> SetChatKeyExchangeAsync(
        Guid chatId,
        string keyExchangePayload,
        CancellationToken ct = default) =>
        SendAsync(
            HttpMethod.Put,
            ApiRoutes.Chats.KeyExchange(chatId),
            new SetChatKeyExchangeRequest(keyExchangePayload),
            ct);

    public Task<ApiResult<GetChatMessagesResponse>> GetChatMessagesAsync(
        Guid chatId,
        Guid? beforeId = null,
        int limit = 50,
        CancellationToken ct = default) =>
        SendAsync<GetChatMessagesResponse>(
            HttpMethod.Get,
            ApiRoutes.Chats.Messages(chatId, beforeId, limit),
            null,
            ct);

    public Task<ApiResult<SendMessageResponse>> SendMessageAsync(
        Guid chatId,
        string content,
        Guid? attachmentId = null,
        CancellationToken ct = default) =>
        SendAsync<SendMessageResponse>(
            HttpMethod.Post,
            ApiRoutes.Chats.Messages(chatId),
            new SendMessageRequest(content, attachmentId),
            ct);

    public Task<ApiResult<RequestAttachmentUploadResponse>> RequestAttachmentUploadAsync(
        Guid chatId,
        long sizeBytes,
        string contentType = "application/octet-stream",
        CancellationToken ct = default) =>
        SendAsync<RequestAttachmentUploadResponse>(
            HttpMethod.Post,
            ApiRoutes.Chats.Attachments(chatId),
            new RequestAttachmentUploadRequest(sizeBytes, contentType),
            ct);

    public Task<ApiResult<GetAttachmentDownloadUrlResponse>> GetAttachmentDownloadUrlAsync(
        Guid attachmentId,
        CancellationToken ct = default) =>
        SendAsync<GetAttachmentDownloadUrlResponse>(
            HttpMethod.Get,
            ApiRoutes.Attachments.ById(attachmentId),
            null,
            ct);

    public async Task<ApiResult> UploadBlobAsync(
        string uploadUrl,
        byte[] encryptedPayload,
        CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, uploadUrl)
            {
                Content = new ByteArrayContent(encryptedPayload),
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

            using var response = await _http.SendAsync(request, ct);
            return response.IsSuccessStatusCode
                ? ApiResult.Success()
                : ApiResult.Failure(await ReadErrorAsync(response, ct));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ApiResult.Failure($"Connection error: {ex.Message}");
        }
    }

    public async Task<ApiResult<byte[]>> DownloadBlobAsync(
        string downloadUrl,
        CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            using var response = await _http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                return ApiResult.Failure<byte[]>(await ReadErrorAsync(response, ct));
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            return ApiResult.Success(bytes);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ApiResult.Failure<byte[]>($"Connection error: {ex.Message}");
        }
    }

    public Task<ApiResult> EditMessageAsync(
        Guid messageId,
        string newContent,
        CancellationToken ct = default) =>
        SendAsync(
            HttpMethod.Put,
            ApiRoutes.Messages.ById(messageId),
            new EditMessageRequest(newContent),
            ct);

    public Task<ApiResult> DeleteMessageAsync(Guid messageId, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, ApiRoutes.Messages.ById(messageId), null, ct);

    public Task<ApiResult<ToggleReactionResponse>> ToggleReactionAsync(
        Guid messageId,
        string emoji,
        CancellationToken ct = default) =>
        SendAsync<ToggleReactionResponse>(
            HttpMethod.Post,
            ApiRoutes.Messages.Reactions(messageId),
            new ToggleReactionRequest(emoji),
            ct);

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }

    private async Task<ApiResult<T>> SendAsync<T>(
        HttpMethod method,
        string relativeUrl,
        object? body,
        CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, relativeUrl);
            if (body is not null)
            {
                request.Content = JsonContent.Create(body, options: JsonOptions);
            }

            using var response = await _http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                return ApiResult.Failure<T>(await ReadErrorAsync(response, ct));
            }

            var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
            return value is null
                ? ApiResult.Failure<T>("Empty server response.")
                : ApiResult.Success(value);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            return ApiResult.Failure<T>($"Connection error: {ex.Message}");
        }
    }

    private async Task<ApiResult> SendAsync(
        HttpMethod method,
        string relativeUrl,
        object? body,
        CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, relativeUrl);
            if (body is not null)
            {
                request.Content = JsonContent.Create(body, options: JsonOptions);
            }

            using var response = await _http.SendAsync(request, ct);
            return response.IsSuccessStatusCode
                ? ApiResult.Success()
                : ApiResult.Failure(await ReadErrorAsync(response, ct));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            return ApiResult.Failure($"Connection error: {ex.Message}");
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync(ct);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase})";
            }

            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.TryGetProperty("detail", out var detail) &&
                detail.ValueKind == JsonValueKind.String)
            {
                return detail.GetString()!;
            }

            if (doc.RootElement.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in errors.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array && prop.Value.GetArrayLength() > 0)
                    {
                        return prop.Value[0].GetString() ?? "Validation error.";
                    }
                }
            }

            if (doc.RootElement.TryGetProperty("title", out var title) &&
                title.ValueKind == JsonValueKind.String)
            {
                return title.GetString()!;
            }

            return raw;
        }
        catch (JsonException)
        {
            return $"HTTP {(int)response.StatusCode}";
        }
    }
}
