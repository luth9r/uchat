using System.Net.Http.Headers;
using uchat.App.Models;
using uchat.Contracts;

namespace uchat.App.Services;

public sealed class SseEventClient : IAsyncDisposable
{
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly TimeSpan _initialRetryDelay;
    private CancellationTokenSource? _cts;
    private Task? _listenTask;

    public SseEventClient(string baseUrl, string sessionToken, TimeSpan? initialRetryDelay = null)
        : this(
            new HttpClient
            {
                BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
                Timeout = Timeout.InfiniteTimeSpan
            },
            sessionToken,
            ownsHttpClient: true,
            initialRetryDelay)
    {
    }

    public SseEventClient(
        HttpClient httpClient,
        string sessionToken,
        bool ownsHttpClient = false,
        TimeSpan? initialRetryDelay = null)
    {
        _http = httpClient;
        _ownsHttpClient = ownsHttpClient;
        _initialRetryDelay = initialRetryDelay ?? TimeSpan.FromMilliseconds(500);
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessionToken);
    }

    public event Action<SseConnectionState>? ConnectionStateChanged;
    public event Action<string, string>? EventReceived;

    public void Start()
    {
        if (_cts is not null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _listenTask = Task.Run(() => ListenLoopAsync(_cts.Token));
    }

    public async ValueTask DisposeAsync()
    {
        if (_cts is not null)
        {
            await _cts.CancelAsync();
            if (_listenTask is not null)
            {
                try
                {
                    await _listenTask;
                }
                catch (OperationCanceledException)
                {
                }
            }

            _cts.Dispose();
            _cts = null;
        }

        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        var attempt = 0;

        while (!ct.IsCancellationRequested)
        {
            ConnectionStateChanged?.Invoke(attempt == 0
                ? SseConnectionState.Connecting
                : SseConnectionState.Reconnecting);

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, ApiRoutes.Events.Stream);
                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    ConnectionStateChanged?.Invoke(SseConnectionState.Disconnected);
                    EventReceived?.Invoke("session.revoked", "{}");
                    return;
                }

                response.EnsureSuccessStatusCode();
                attempt = 0;
                ConnectionStateChanged?.Invoke(SseConnectionState.Connected);

                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var reader = new StreamReader(stream);

                string? currentEvent = null;
                string? currentData = null;

                while (!ct.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(ct);
                    if (line is null)
                    {
                        break;
                    }

                    if (line.Length == 0)
                    {
                        if (!string.IsNullOrEmpty(currentEvent) && !string.IsNullOrEmpty(currentData))
                        {
                            EventReceived?.Invoke(currentEvent, currentData);
                            if (currentEvent == "session.revoked")
                            {
                                ConnectionStateChanged?.Invoke(SseConnectionState.Disconnected);
                                return;
                            }
                        }

                        currentEvent = null;
                        currentData = null;
                        continue;
                    }

                    if (line.StartsWith(':'))
                    {
                        continue;
                    }

                    if (line.StartsWith("event:", StringComparison.Ordinal))
                    {
                        currentEvent = line["event:".Length..].Trim();
                    }
                    else if (line.StartsWith("data:", StringComparison.Ordinal))
                    {
                        currentData = line["data:".Length..].Trim();
                    }
                }

                if (!ct.IsCancellationRequested)
                {
                    ConnectionStateChanged?.Invoke(SseConnectionState.Reconnecting);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                ConnectionStateChanged?.Invoke(SseConnectionState.Disconnected);
                return;
            }
            catch (Exception)
            {
                ConnectionStateChanged?.Invoke(SseConnectionState.Reconnecting);
            }

            try
            {
                var delayMs = Math.Min(_initialRetryDelay.TotalMilliseconds * Math.Pow(2, attempt), 2_000);
                attempt++;
                await Task.Delay(TimeSpan.FromMilliseconds(delayMs), ct);
            }
            catch (OperationCanceledException)
            {
                ConnectionStateChanged?.Invoke(SseConnectionState.Disconnected);
                return;
            }
        }
    }
}
