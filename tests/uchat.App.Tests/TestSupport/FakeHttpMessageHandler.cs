using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace uchat.App.Tests.TestSupport;

internal sealed class FakeHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken) =>
        responder(request, cancellationToken);
}

internal sealed class HangingHttpMessageHandler : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}

internal sealed class ControllableSseStream : Stream
{
    private readonly Channel<ReadOnlyMemory<byte>> _chunks = Channel.CreateUnbounded<ReadOnlyMemory<byte>>();
    private ReadOnlyMemory<byte> _current;

    public void PushEvent(string eventType, string jsonPayload)
    {
        var frame = $"event: {eventType}\ndata: {jsonPayload}\n\n";
        _chunks.Writer.TryWrite(Encoding.UTF8.GetBytes(frame));
    }

    public void Complete() => _chunks.Writer.TryComplete();

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException("Use ReadAsync for SSE stream consumption.");

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        while (_current.IsEmpty)
        {
            if (!_chunks.Reader.TryRead(out var next))
            {
                if (!await _chunks.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    return 0;
                }

                continue;
            }

            _current = next;
        }

        var bytesToCopy = Math.Min(buffer.Length, _current.Length);
        _current[..bytesToCopy].CopyTo(buffer);
        _current = _current[bytesToCopy..];
        return bytesToCopy;
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

internal sealed class FakeHttpRouter
{
    private readonly List<RouteEntry> _routes = [];

    public void Map(
        HttpMethod method,
        string pathOrPathAndQuery,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        var matchQuery = pathOrPathAndQuery.Contains('?', StringComparison.Ordinal);
        _routes.Add(new RouteEntry(method, pathOrPathAndQuery, matchQuery, handler));
    }

    public void Map(
        HttpMethod method,
        string pathOrPathAndQuery,
        Func<HttpRequestMessage, HttpResponseMessage> handler) =>
        Map(method, pathOrPathAndQuery, (req, _) => Task.FromResult(handler(req)));

    public FakeHttpMessageHandler BuildHandler() =>
        new(async (req, ct) =>
        {
            var uri = req.RequestUri!;
            for (var i = _routes.Count - 1; i >= 0; i--)
            {
                var route = _routes[i];
                if (route.Method != req.Method)
                {
                    continue;
                }

                var candidate = route.MatchQuery ? uri.PathAndQuery : uri.AbsolutePath;
                if (string.Equals(candidate, route.Pattern, StringComparison.Ordinal))
                {
                    return await route.Handler(req, ct).ConfigureAwait(false);
                }
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

    private sealed record RouteEntry(
        HttpMethod Method,
        string Pattern,
        bool MatchQuery,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Handler);
}

internal static class TestHttp
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static HttpResponseMessage Json<T>(HttpStatusCode status, T payload) =>
        new(status)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(payload, JsonOptions),
                Encoding.UTF8,
                "application/json"),
        };

    public static HttpResponseMessage Problem(
        HttpStatusCode status,
        string rawBody,
        string mediaType = "application/problem+json") =>
        new(status)
        {
            Content = new StringContent(rawBody, Encoding.UTF8, mediaType),
        };

    public static HttpResponseMessage Empty(HttpStatusCode status) => new(status);

    public static async Task<T?> ReadJsonAsync<T>(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Content is null)
        {
            return default;
        }

        var raw = await request.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(raw, JsonOptions);
    }
}
