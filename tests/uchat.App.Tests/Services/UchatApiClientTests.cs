using System.Net;
using Shouldly;
using uchat.App.Services;
using uchat.App.Tests.TestSupport;
using uchat.Contracts;

namespace uchat.App.Tests;

public sealed class UchatApiClientTests
{
    [Fact]
    public void Constructor_WithBaseUrlString_NormalizesBaseAddress()
    {
        using var client = new UchatApiClient("http://127.0.0.1:5000///");

        client.BaseAddress.ShouldBe("http://127.0.0.1:5000");
    }

    [Fact]
    public void SetBaseUrl_NormalizesTrailingSlash()
    {
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(TestHttp.Empty(HttpStatusCode.OK)));
        using var http = new HttpClient(handler);
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        client.SetBaseUrl("http://127.0.0.1:5000///");

        client.BaseAddress.ShouldBe("http://127.0.0.1:5000");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task SetBearerToken_NullOrWhitespace_ClearsAuthorizationHeader(string? clearedToken)
    {
        var headers = new List<string?>();
        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            headers.Add(req.Headers.Authorization?.ToString());
            return Task.FromResult(TestHttp.Empty(HttpStatusCode.NoContent));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        client.SetBearerToken("tok-abc");
        await client.LogoutAsync();

        client.SetBearerToken(clearedToken);
        await client.LogoutAsync();

        headers.ShouldBe(["Bearer tok-abc", null]);
    }

    [Fact]
    public async Task RegisterAsync_SendsPostPayloadAndParsesAuthResponse()
    {
        var userId = Guid.NewGuid();
        HttpMethod? method = null;
        string? path = null;
        RegisterRequest? body = null;

        using var handler = new FakeHttpMessageHandler(async (req, ct) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            body = await TestHttp.ReadJsonAsync<RegisterRequest>(req, ct);
            return TestHttp.Json(HttpStatusCode.Created, new AuthResponse(userId, "reg-tok", "pub", "enc"));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.RegisterAsync("INV123", "auth-hash", "pub-key", "enc-priv");

        result.IsSuccess.ShouldBeTrue("Registration response should succeed.");
        result.Value!.UserId.ShouldBe(userId, "Parsed user ID should match response.");
        result.Value.SessionToken.ShouldBe("reg-tok", "Parsed session token should match response.");
        method.ShouldBe(HttpMethod.Post, "Register should use HTTP POST.");
        path.ShouldBe(ApiRoutes.Auth.Register, "Register should hit registration route.");
        body.ShouldBe(new RegisterRequest("INV123", "auth-hash", "pub-key", "enc-priv"), "Request body should match arguments.");
    }

    [Fact]
    public async Task LoginAsync_SendsPostPayloadAndParsesAuthResponse()
    {
        var userId = Guid.NewGuid();
        HttpMethod? method = null;
        string? path = null;
        LoginRequest? body = null;

        using var handler = new FakeHttpMessageHandler(async (req, ct) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            body = await TestHttp.ReadJsonAsync<LoginRequest>(req, ct);
            return TestHttp.Json(HttpStatusCode.OK, new AuthResponse(userId, "login-tok", "pub", "enc"));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.LoginAsync(userId, "client-hash");

        result.IsSuccess.ShouldBeTrue("Login should succeed on HTTP 200.");
        result.Value!.SessionToken.ShouldBe("login-tok", "Parsed session token should match response.");
        method.ShouldBe(HttpMethod.Post, "Login should use HTTP POST.");
        path.ShouldBe(ApiRoutes.Auth.Login, "Login should hit login route.");
        body.ShouldBe(new LoginRequest(userId, "client-hash"), "Login body should carry userId and auth hash.");
    }

    [Fact]
    public async Task LogoutAsync_SendsPostToLogoutRouteWithNoBody()
    {
        HttpMethod? method = null;
        string? path = null;
        HttpContent? content = null;

        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            content = req.Content;
            return Task.FromResult(TestHttp.Empty(HttpStatusCode.NoContent));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.LogoutAsync();

        result.IsSuccess.ShouldBeTrue("Logout should succeed on HTTP 204.");
        method.ShouldBe(HttpMethod.Post, "Logout should use HTTP POST.");
        path.ShouldBe(ApiRoutes.Auth.Logout, "Logout should hit logout route.");
        content.ShouldBeNull("Logout should not attach a request body.");
    }

    [Fact]
    public async Task ChangePasswordAsync_SendsPutRequestAndParsesNewSessionToken()
    {
        HttpMethod? method = null;
        string? path = null;
        ChangePasswordRequest? body = null;

        using var handler = new FakeHttpMessageHandler(async (req, ct) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            body = await TestHttp.ReadJsonAsync<ChangePasswordRequest>(req, ct);
            return TestHttp.Json(HttpStatusCode.OK, new ChangePasswordResponse("rotated-token-123"));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);
        client.SetBearerToken("old-token");

        var result = await client.ChangePasswordAsync("old-hash", "new-hash", "new-enc-key");

        result.IsSuccess.ShouldBeTrue("Change password should succeed on HTTP 200.");
        result.Value!.NewSessionToken.ShouldBe("rotated-token-123", "Response should carry rotated session token.");
        method.ShouldBe(HttpMethod.Put, "Change password should use HTTP PUT.");
        path.ShouldBe(ApiRoutes.Users.ChangePassword, "Change password should hit change-password route.");
        body.ShouldBe(new ChangePasswordRequest("old-hash", "new-hash", "new-enc-key"), "Request body should carry all three credentials.");
    }

    [Fact]
    public async Task CreateInviteAsync_SendsPostWithTypeAndTtl()
    {
        HttpMethod? method = null;
        string? path = null;
        CreateInviteRequest? body = null;
        var expiresAt = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

        using var handler = new FakeHttpMessageHandler(async (req, ct) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            body = await TestHttp.ReadJsonAsync<CreateInviteRequest>(req, ct);
            return TestHttp.Json(
                HttpStatusCode.Created,
                new CreateInviteResponse(Guid.NewGuid(), "CODE1", "uchat://invite/chat/CODE1", InviteType.DirectChat, expiresAt));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.CreateInviteAsync(InviteType.DirectChat, ttlMinutes: 60);

        result.IsSuccess.ShouldBeTrue("Create invite should succeed on HTTP 201.");
        result.Value!.Code.ShouldBe("CODE1", "Parsed invite code should match response.");
        method.ShouldBe(HttpMethod.Post, "Create invite should use HTTP POST.");
        path.ShouldBe(ApiRoutes.Invites.Create, "Create invite should hit invites creation route.");
        body.ShouldBe(new CreateInviteRequest(InviteType.DirectChat, 60), "Request body should carry invite type and TTL.");
    }

    [Fact]
    public async Task AcceptChatInviteAsync_SendsPostWithCodeAndParsesResponse()
    {
        var chatId = Guid.NewGuid();
        var peerId = Guid.NewGuid();
        HttpMethod? method = null;
        string? path = null;
        AcceptChatInviteRequest? body = null;

        using var handler = new FakeHttpMessageHandler(async (req, ct) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            body = await TestHttp.ReadJsonAsync<AcceptChatInviteRequest>(req, ct);
            return TestHttp.Json(HttpStatusCode.OK, new AcceptChatInviteResponse(chatId, peerId, "peer-pub"));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.AcceptChatInviteAsync("CHATCODE");

        result.IsSuccess.ShouldBeTrue("Accept invite should succeed on HTTP 200.");
        result.Value!.ChatId.ShouldBe(chatId, "Parsed chat ID should match response.");
        method.ShouldBe(HttpMethod.Post, "Accept invite should use HTTP POST.");
        path.ShouldBe(ApiRoutes.Invites.Accept, "Accept invite should hit invite acceptance route.");
        body.ShouldBe(new AcceptChatInviteRequest("CHATCODE"), "Request body should carry extracted invite code.");
    }

    [Fact]
    public async Task GetChatsAsync_SendsGetAndParsesChats()
    {
        var chatId = Guid.NewGuid();
        var peerId = Guid.NewGuid();
        HttpMethod? method = null;
        string? path = null;

        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            return Task.FromResult(TestHttp.Json(HttpStatusCode.OK, new[] { new ChatDto(chatId, peerId, "peer-pub", null) }));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatsAsync();

        result.IsSuccess.ShouldBeTrue("Get chats should succeed on HTTP 200.");
        result.Value!.Count.ShouldBe(1, "Parsed chat list should have 1 item.");
        result.Value[0].ChatId.ShouldBe(chatId, "Parsed chat entry should preserve ChatId.");
        method.ShouldBe(HttpMethod.Get, "Get chats should use HTTP GET.");
        path.ShouldBe(ApiRoutes.Chats.List, "Get chats should hit chats list route.");
    }

    [Fact]
    public async Task GetChatMessagesAsync_WithoutBeforeId_SendsLimitQueryOnly()
    {
        var chatId = Guid.NewGuid();
        string? pathAndQuery = null;

        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            pathAndQuery = req.RequestUri?.PathAndQuery;
            return Task.FromResult(TestHttp.Json(HttpStatusCode.OK, new GetChatMessagesResponse([], null, false)));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatMessagesAsync(chatId, beforeId: null, limit: 25);

        result.IsSuccess.ShouldBeTrue("Fetching messages without cursor should succeed.");
        pathAndQuery.ShouldBe(ApiRoutes.Chats.Messages(chatId, beforeId: null, limit: 25), "Query string should omit beforeId when null.");
    }

    [Fact]
    public async Task GetChatMessagesAsync_WithBeforeId_IncludesCursorAndLimitInQuery()
    {
        var chatId = Guid.NewGuid();
        var beforeId = Guid.NewGuid();
        string? pathAndQuery = null;

        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            pathAndQuery = req.RequestUri?.PathAndQuery;
            return Task.FromResult(TestHttp.Json(HttpStatusCode.OK, new GetChatMessagesResponse([], null, false)));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatMessagesAsync(chatId, beforeId: beforeId, limit: 10);

        result.IsSuccess.ShouldBeTrue("Fetching paginated messages should succeed.");
        pathAndQuery.ShouldBe(ApiRoutes.Chats.Messages(chatId, beforeId: beforeId, limit: 10), "Query string should include both beforeId and limit.");
    }

    [Fact]
    public async Task SendMessageAsync_SendsBearerHeaderAndParsesResponse()
    {
        var chatId = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        var sentAt = new DateTime(2026, 11, 29, 20, 0, 0, DateTimeKind.Utc);
        string? authHeader = null;
        string? path = null;
        SendMessageRequest? body = null;

        using var handler = new FakeHttpMessageHandler(async (req, ct) =>
        {
            authHeader = req.Headers.Authorization?.ToString();
            path = req.RequestUri?.AbsolutePath;
            body = await TestHttp.ReadJsonAsync<SendMessageRequest>(req, ct);
            return TestHttp.Json(HttpStatusCode.Created, new SendMessageResponse(messageId, sentAt));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);
        client.SetBearerToken("secret-token");

        var result = await client.SendMessageAsync(chatId, "encrypted-payload");

        result.IsSuccess.ShouldBeTrue("Send message should succeed on HTTP 201.");
        result.Value!.MessageId.ShouldBe(messageId, "Parsed message ID should match server response.");
        authHeader.ShouldBe("Bearer secret-token", "Request should include configured Bearer token.");
        path.ShouldBe(ApiRoutes.Chats.Messages(chatId), "Request should hit chat messages route.");
        body.ShouldBe(new SendMessageRequest("encrypted-payload"), "Request body should carry encrypted content.");
    }

    [Fact]
    public async Task EditMessageAsync_SendsPutRequestWithUpdatedContent()
    {
        var messageId = Guid.NewGuid();
        HttpMethod? method = null;
        string? path = null;
        EditMessageRequest? body = null;

        using var handler = new FakeHttpMessageHandler(async (req, ct) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            body = await TestHttp.ReadJsonAsync<EditMessageRequest>(req, ct);
            return TestHttp.Empty(HttpStatusCode.NoContent);
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.EditMessageAsync(messageId, "updated-ciphertext");

        result.IsSuccess.ShouldBeTrue("Edit message should succeed on HTTP 204.");
        method.ShouldBe(HttpMethod.Put, "Edit message should use HTTP PUT.");
        path.ShouldBe(ApiRoutes.Messages.ById(messageId), "Edit message should target message ID route.");
        body.ShouldBe(new EditMessageRequest("updated-ciphertext"), "Edit body should carry updated ciphertext.");
    }

    [Fact]
    public async Task DeleteMessageAsync_SendsDeleteWithNoBody()
    {
        var messageId = Guid.NewGuid();
        HttpMethod? method = null;
        string? path = null;
        HttpContent? content = null;

        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            content = req.Content;
            return Task.FromResult(TestHttp.Empty(HttpStatusCode.NoContent));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.DeleteMessageAsync(messageId);

        result.IsSuccess.ShouldBeTrue("Delete message should succeed on HTTP 204.");
        method.ShouldBe(HttpMethod.Delete, "Delete message should use HTTP DELETE.");
        path.ShouldBe(ApiRoutes.Messages.ById(messageId), "Delete message should target message ID route.");
        content.ShouldBeNull("Delete request should not attach a body.");
    }

    [Fact]
    public async Task SetChatKeyExchangeAsync_SendsPutRequestWithPayloadAndBearerToken()
    {
        var chatId = Guid.NewGuid();
        HttpMethod? method = null;
        string? path = null;
        string? authHeader = null;
        SetChatKeyExchangeRequest? capturedBody = null;

        using var handler = new FakeHttpMessageHandler(async (req, ct) =>
        {
            method = req.Method;
            path = req.RequestUri?.AbsolutePath;
            authHeader = req.Headers.Authorization?.ToString();
            capturedBody = await TestHttp.ReadJsonAsync<SetChatKeyExchangeRequest>(req, ct);
            return TestHttp.Empty(HttpStatusCode.NoContent);
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);
        client.SetBearerToken("kem-token");

        var result = await client.SetChatKeyExchangeAsync(chatId, "kem-payload-base64");

        result.IsSuccess.ShouldBeTrue("Key exchange update should succeed on HTTP 204.");
        method.ShouldBe(HttpMethod.Put, "Key exchange update should use HTTP PUT.");
        path.ShouldBe(ApiRoutes.Chats.KeyExchange(chatId), "Key exchange update should target /api/chats/{chatId}/key-exchange.");
        authHeader.ShouldBe("Bearer kem-token", "Key exchange update should include Bearer token.");
        capturedBody.ShouldBe(new SetChatKeyExchangeRequest("kem-payload-base64"));
    }

    [Fact]
    public async Task LoginAsync_ProblemDetailsWithDetail_ReturnsDetailMessage()
    {
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            TestHttp.Problem(HttpStatusCode.Unauthorized, """{"title":"Unauthorized","status":401,"detail":"Invalid credentials."}""")));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.LoginAsync(Guid.NewGuid(), "hash123456");

        result.IsSuccess.ShouldBeFalse("HTTP 401 should fail.");
        result.ErrorMessage.ShouldBe("Invalid credentials.", "ProblemDetails detail field should take priority.");
    }

    [Fact]
    public async Task RegisterAsync_ProblemDetailsWithValidationErrors_ReturnsFirstValidationError()
    {
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            TestHttp.Problem(HttpStatusCode.BadRequest, """{"title":"Validation Failed","errors":{"InviteCode":["Invite code is expired."]}}""")));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.RegisterAsync("BAD", "hash", "pub", "enc");

        result.IsSuccess.ShouldBeFalse("HTTP 400 should fail.");
        result.ErrorMessage.ShouldBe("Invite code is expired.", "First validation error should override generic title.");
    }

    [Fact]
    public async Task GetChatsAsync_ProblemDetailsWithTitleOnly_ReturnsTitle()
    {
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            TestHttp.Problem(HttpStatusCode.Forbidden, """{"title":"Session revoked","status":403}""")));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatsAsync();

        result.IsSuccess.ShouldBeFalse("HTTP 403 should fail.");
        result.ErrorMessage.ShouldBe("Session revoked", "Title should be returned when detail and errors are absent.");
    }

    [Fact]
    public async Task GetChatsAsync_UnknownJsonObject_ReturnsRawJsonBody()
    {
        const string rawJson = """{"error":"custom_code"}""";
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            TestHttp.Problem(HttpStatusCode.BadGateway, rawJson, "application/json")));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatsAsync();

        result.IsSuccess.ShouldBeFalse("HTTP 502 should fail.");
        result.ErrorMessage.ShouldBe(rawJson, "Unrecognized JSON error object should return raw payload.");
    }

    [Fact]
    public async Task GetChatsAsync_InvalidJsonErrorBody_ReturnsStatusCodeFallback()
    {
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            TestHttp.Problem(HttpStatusCode.InternalServerError, "<html>500 Error</html>", "text/html")));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatsAsync();

        result.IsSuccess.ShouldBeFalse("HTTP 500 with HTML body should fail.");
        result.ErrorMessage.ShouldBe("HTTP 500", "Invalid JSON should fall back to HTTP status code.");
    }

    [Fact]
    public async Task GetChatsAsync_EmptyErrorBody_ReturnsStatusCodeAndReasonPhrase()
    {
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                ReasonPhrase = "Maintenance Window",
                Content = new StringContent(string.Empty),
            }));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatsAsync();

        result.IsSuccess.ShouldBeFalse("HTTP 503 with empty body should fail.");
        result.ErrorMessage.ShouldBe("HTTP 503 (Maintenance Window)", "Empty error body should format status code and reason phrase.");
    }

    [Fact]
    public async Task GetChatsAsync_SuccessWithJsonNullBody_ReturnsEmptyServerResponseFailure()
    {
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            TestHttp.Problem(HttpStatusCode.OK, "null", "application/json")));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatsAsync();

        result.IsSuccess.ShouldBeFalse("Null JSON response payload should fail cleanly.");
        result.ErrorMessage.ShouldBe("Empty server response.", "Null JSON body should report empty server response.");
    }

    [Fact]
    public async Task GetChatsAsync_WhenHttpRequestFails_ReturnsConnectionErrorFailure()
    {
        using var handler = new FakeHttpMessageHandler((_, _) =>
            throw new HttpRequestException("Host unreachable"));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.GetChatsAsync();

        result.IsSuccess.ShouldBeFalse("Network exception should produce failure result.");
        result.ErrorMessage.ShouldBe("Connection error: Host unreachable", "Error message should include connection exception detail.");
    }

    [Fact]
    public async Task DeleteMessageAsync_WhenHttpRequestFails_ReturnsConnectionErrorFailure()
    {
        using var handler = new FakeHttpMessageHandler((_, _) =>
            throw new HttpRequestException("Reset by peer"));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        var result = await client.DeleteMessageAsync(Guid.NewGuid());

        result.IsSuccess.ShouldBeFalse("Void API request should translate HttpRequestException into ApiResult failure.");
        result.ErrorMessage.ShouldBe("Connection error: Reset by peer", "Error message should include connection exception detail.");
    }

    [Fact]
    public async Task GetChatsAsync_WhenCancelled_PropagatesOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        using var handler = new FakeHttpMessageHandler((_, ct) => Task.FromCanceled<HttpResponseMessage>(ct));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        using var client = new UchatApiClient(http, ownsHttpClient: false);

        await Should.ThrowAsync<OperationCanceledException>(() => client.GetChatsAsync(cts.Token));
    }
}
