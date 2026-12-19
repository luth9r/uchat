using uchat.App.Services;

namespace uchat.App.DependencyInjection;

public interface IUchatApiClientFactory
{
    UchatApiClient Create(string serverUrl);
}

public interface ISseEventClientFactory
{
    SseEventClient Create(string serverUrl, string sessionToken);
}

internal sealed class DefaultUchatApiClientFactory : IUchatApiClientFactory
{
    public UchatApiClient Create(string serverUrl) => new(serverUrl);
}

internal sealed class DefaultSseEventClientFactory : ISseEventClientFactory
{
    public SseEventClient Create(string serverUrl, string sessionToken) => new(serverUrl, sessionToken);
}
