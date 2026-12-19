using System.Net;
using System.Text;
using Shouldly;
using uchat.App.Models;
using uchat.App.Services;
using uchat.App.Tests.TestSupport;
using uchat.Contracts;

namespace uchat.App.Tests;

public sealed class SseEventClientTests
{
    private const string MessageSentPayload = """{"ChatId":"0195c8a2-0000-7000-8000-000000000001","Payload":{}}""";

    [Fact]
    public async Task Start_ParsesEventsIgnoresKeepaliveAndDisconnectsOnSessionRevoked()
    {
        const string sseBody =
            ": keepalive\n\n" +
            "event: message.sent\n" +
            $"data: {MessageSentPayload}\n\n" +
            "event: session.revoked\n" +
            "data: {\"reason\":\"expired\"}\n\n";

        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(sseBody, Encoding.UTF8, "text/event-stream"),
            }));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        await using var client = new SseEventClient(http, "token-123", ownsHttpClient: false);
        var probe = new SseTestProbe(client);

        client.Start();
        await probe.WaitForStateAsync(SseConnectionState.Disconnected);

        probe.Events.ShouldBe(
        [
            ("message.sent", MessageSentPayload),
            ("session.revoked", "{\"reason\":\"expired\"}"),
        ], "Keepalive lines should be ignored while named SSE events are emitted in order.");
        probe.States.ShouldBe(
        [
            SseConnectionState.Connecting,
            SseConnectionState.Connected,
            SseConnectionState.Disconnected,
        ], "Stream lifecycle should progress Connecting -> Connected -> Disconnected.");
    }

    [Fact]
    public async Task Start_SendsBearerHeaderToEventsStreamEndpoint()
    {
        string? authHeader = null;
        string? requestPath = null;

        using var handler = new FakeHttpMessageHandler((req, _) =>
        {
            authHeader = req.Headers.Authorization?.ToString();
            requestPath = req.RequestUri?.AbsolutePath;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("event: session.revoked\ndata: {}\n\n", Encoding.UTF8, "text/event-stream"),
            });
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        await using var client = new SseEventClient(http, "bearer-xyz", ownsHttpClient: false);
        var probe = new SseTestProbe(client);

        client.Start();
        await probe.WaitForEventAsync("session.revoked");

        authHeader.ShouldBe("Bearer bearer-xyz", "SSE request should carry configured Bearer token.");
        requestPath.ShouldBe(ApiRoutes.Events.Stream, "SSE client should target /api/events.");
    }

    [Fact]
    public async Task Start_CalledTwice_OpensOnlyOneStream()
    {
        var callCount = 0;
        var streamOpened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using var handler = new FakeHttpMessageHandler(async (_, ct) =>
        {
            Interlocked.Increment(ref callCount);
            streamOpened.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
            return TestHttp.Empty(HttpStatusCode.OK);
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        await using var client = new SseEventClient(http, "token-123", ownsHttpClient: false);

        client.Start();
        client.Start();
        await streamOpened.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Volatile.Read(ref callCount).ShouldBe(1, "Calling Start() repeatedly must remain idempotent.");
    }

    [Fact]
    public async Task Start_WhenUnauthorized_EmitsSessionRevokedAndDisconnectsWithoutRetry()
    {
        var callCount = 0;
        using var handler = new FakeHttpMessageHandler((_, _) =>
        {
            Interlocked.Increment(ref callCount);
            return Task.FromResult(TestHttp.Empty(HttpStatusCode.Unauthorized));
        });
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        await using var client = new SseEventClient(http, "bad-token", ownsHttpClient: false);
        var probe = new SseTestProbe(client);

        client.Start();
        var data = await probe.WaitForEventAsync("session.revoked");

        data.ShouldBe("{}", "Unauthorized stream should synthesize session.revoked event.");
        probe.States.ShouldBe([SseConnectionState.Connecting, SseConnectionState.Disconnected], "Unauthorized stream should disconnect immediately.");
        Volatile.Read(ref callCount).ShouldBe(1, "Unauthorized stream must not retry.");
    }

    [Fact]
    public async Task Start_WhenStreamFailsOnce_TransitionsToReconnectingAndRecovers()
    {
        var attemptCount = 0;
        using var handler = new FakeHttpMessageHandler((_, _) =>
        {
            if (Interlocked.Increment(ref attemptCount) == 1)
            {
                throw new HttpRequestException("Simulated network drop");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "event: session.revoked\ndata: {}\n\n",
                    Encoding.UTF8,
                    "text/event-stream"),
            });
        });

        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        await using var client = new SseEventClient(
            http,
            "token-123",
            ownsHttpClient: false,
            initialRetryDelay: TimeSpan.FromMilliseconds(15));
        var probe = new SseTestProbe(client);

        client.Start();
        await probe.WaitForStateAsync(SseConnectionState.Connected);

        Volatile.Read(ref attemptCount).ShouldBeGreaterThanOrEqualTo(2, "SSE client should retry after initial connection error.");
        probe.States.ShouldContain(SseConnectionState.Reconnecting, "Failure should transition state through Reconnecting.");
        probe.States.ShouldContain(SseConnectionState.Connected, "Retry success should transition state to Connected.");
    }

    [Fact]
    public async Task DisposeAsync_WhileStreamOpen_CancelsRequestAndTransitionsToDisconnected()
    {
        using var sseStream = new ControllableSseStream();
        using var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(sseStream),
            }));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:5000/") };
        var client = new SseEventClient(http, "token-123", ownsHttpClient: false);
        var probe = new SseTestProbe(client);

        client.Start();
        await probe.WaitForStateAsync(SseConnectionState.Connected);

        await client.DisposeAsync();

        probe.States.ShouldBe([
            SseConnectionState.Connecting,
            SseConnectionState.Connected,
            SseConnectionState.Disconnected,
        ]);
    }
}
