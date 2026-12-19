using System.Text.Json;
using uchat.Contracts;

namespace uchat.App.Services;

public sealed record ClientConfig(
    string DefaultServerUrl = "http://127.0.0.1:5000",
    long MaxAttachmentBytes = ProtocolLimits.AttachmentMaxBytes,
    int HistoryPageSize = ProtocolLimits.DefaultHistoryPageSize)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static ClientConfig Load(string? filePath = null)
    {
        var config = new ClientConfig();
        var path = filePath ?? Path.Combine(AppContext.BaseDirectory, "client.config.json");

        if (File.Exists(path))
        {
            try
            {
                var json = File.ReadAllText(path);
                var parsed = JsonSerializer.Deserialize<ClientConfig>(json, JsonOptions);
                if (parsed is not null)
                {
                    config = new ClientConfig(
                        string.IsNullOrWhiteSpace(parsed.DefaultServerUrl)
                            ? config.DefaultServerUrl
                            : parsed.DefaultServerUrl.Trim(),
                        parsed.MaxAttachmentBytes > 0
                            ? parsed.MaxAttachmentBytes
                            : config.MaxAttachmentBytes,
                        parsed.HistoryPageSize > 0
                            ? parsed.HistoryPageSize
                            : config.HistoryPageSize);
                }
            }
            catch (JsonException)
            {
                // Fall back to safe defaults if client.config.json is malformed.
            }
        }

        var envServerUrl = Environment.GetEnvironmentVariable("UCHAT_SERVER_URL");
        if (!string.IsNullOrWhiteSpace(envServerUrl))
        {
            config = config with { DefaultServerUrl = envServerUrl.Trim() };
        }

        return config;
    }
}
