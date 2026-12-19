using System.Text.Json;

namespace uchat.App.Services;

public sealed record UserPreferences(
    bool IsLightTheme = false,
    bool SendWithEnter = true,
    bool AutoLoadImagePreviews = true,
    int DoubleClickActionIndex = 0,
    string QuickReactionEmoji = "❤️");

public sealed class LocalAccountStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly string[] AvatarPalette =
    [
        "#E17076", "#FAA774", "#A695E7", "#7BC862",
        "#6EC9CB", "#65AADD", "#EE7AAE", "#E5B842",
    ];

    private static readonly HashSet<string> AllowedAvatarExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif",
    };

    private readonly string _filePath;
    private LocalProfile _profile;

    public LocalAccountStore(string? filePath = null)
    {
        _filePath = filePath ?? GetDefaultFilePath();
        _profile = Load();
    }

    public Guid? GetUserId() => _profile.UserId;

    public void SaveUserId(Guid userId)
    {
        _profile = _profile with { UserId = userId };
        Save();
    }

    public string? GetLastServerUrl() => _profile.LastServerUrl;

    public void SaveLastServerUrl(string? serverUrl)
    {
        var trimmed = string.IsNullOrWhiteSpace(serverUrl) ? null : serverUrl.Trim();
        _profile = _profile with { LastServerUrl = trimmed };
        Save();
    }

    public UserPreferences GetPreferences() => _profile.Preferences ?? new UserPreferences();

    public void SavePreferences(UserPreferences preferences)
    {
        _profile = _profile with { Preferences = preferences };
        Save();
    }

    public bool IsChatPinned(Guid chatId) => _profile.PinnedChatIds?.Contains(chatId) == true;

    public void SetChatPinned(Guid chatId, bool isPinned)
    {
        var pinned = _profile.PinnedChatIds is null
            ? new HashSet<Guid>()
            : [.. _profile.PinnedChatIds];

        if (isPinned)
        {
            pinned.Add(chatId);
        }
        else
        {
            pinned.Remove(chatId);
        }

        _profile = _profile with { PinnedChatIds = pinned };
        Save();
    }

    public string GetContactName(Guid peerUserId) =>
        _profile.ContactAliases.TryGetValue(peerUserId, out var alias) && !string.IsNullOrWhiteSpace(alias)
            ? alias
            : $"Peer {peerUserId.ToString("N")[..8]}";

    public void SetContactName(Guid peerUserId, string name)
    {
        var trimmed = name.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            _profile.ContactAliases.Remove(peerUserId);
        }
        else
        {
            _profile.ContactAliases[peerUserId] = trimmed;
        }

        Save();
    }

    public string? GetContactAvatarPath(Guid peerUserId) =>
        _profile.ContactAvatars.TryGetValue(peerUserId, out var path) && File.Exists(path)
            ? path
            : null;

    public void SetContactAvatarPath(Guid peerUserId, string? path)
    {
        DeleteManagedAvatarIfPresent(peerUserId, exceptPath: path);
        if (string.IsNullOrWhiteSpace(path))
        {
            _profile.ContactAvatars.Remove(peerUserId);
        }
        else
        {
            _profile.ContactAvatars[peerUserId] = path.Trim();
        }

        Save();
    }

    public async Task<string> SaveContactAvatarAsync(
        Guid peerUserId,
        Stream sourceStream,
        string? originalFileName,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sourceStream);

        var avatarsDir = GetAvatarsDirectory();
        Directory.CreateDirectory(avatarsDir);

        var rawExt = Path.GetExtension(originalFileName)?.Trim();
        var ext = !string.IsNullOrEmpty(rawExt) && AllowedAvatarExtensions.Contains(rawExt)
            ? rawExt.ToLowerInvariant()
            : ".img";

        var targetPath = Path.Combine(avatarsDir, $"{peerUserId:N}_{Guid.NewGuid():N}{ext}");
        await using (var targetStream = File.Create(targetPath))
        {
            await sourceStream.CopyToAsync(targetStream, ct);
        }

        SetContactAvatarPath(peerUserId, targetPath);
        return targetPath;
    }

    private string GetAvatarsDirectory()
    {
        var baseDir = Path.GetDirectoryName(_filePath);
        return string.IsNullOrEmpty(baseDir)
            ? Path.Combine(Path.GetTempPath(), "uchat", "avatars")
            : Path.Combine(baseDir, "avatars");
    }

    private void DeleteManagedAvatarIfPresent(Guid peerUserId, string? exceptPath)
    {
        if (!_profile.ContactAvatars.TryGetValue(peerUserId, out var existingPath) ||
            string.IsNullOrWhiteSpace(existingPath) ||
            string.Equals(existingPath, exceptPath, StringComparison.Ordinal))
        {
            return;
        }

        var avatarsFullDir = Path.GetFullPath(GetAvatarsDirectory());
        var existingFullPath = Path.GetFullPath(existingPath);
        if (existingFullPath.StartsWith(avatarsFullDir, StringComparison.Ordinal) &&
            File.Exists(existingFullPath))
        {
            File.Delete(existingFullPath);
        }
    }

    public static string GetInitials(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return "?";
        }

        var parts = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 1)
        {
            return char.ToUpperInvariant(parts[0][0]).ToString();
        }

        return string.Concat(
            char.ToUpperInvariant(parts[0][0]),
            char.ToUpperInvariant(parts[1][0]));
    }

    public static string GetAvatarColorHex(Guid peerUserId)
    {
        var index = Math.Abs(peerUserId.GetHashCode()) % AvatarPalette.Length;
        return AvatarPalette[index];
    }

    private LocalProfile Load()
    {
        if (!File.Exists(_filePath))
        {
            return new LocalProfile(null, [], []);
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            var loaded = JsonSerializer.Deserialize<LocalProfile>(json, JsonOptions);
            return loaded is null
                ? new LocalProfile(null, [], [])
                : new LocalProfile(
                    loaded.UserId,
                    loaded.ContactAliases ?? [],
                    loaded.ContactAvatars ?? [],
                    loaded.LastServerUrl,
                    loaded.Preferences,
                    loaded.PinnedChatIds ?? []);
        }
        catch (JsonException)
        {
            return new LocalProfile(null, [], []);
        }
    }

    private void Save()
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(_profile, JsonOptions);
        File.WriteAllText(_filePath, json);
    }

    private static string GetDefaultFilePath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(appData, "uchat", "profile.json");
    }

    private sealed record LocalProfile(
        Guid? UserId,
        Dictionary<Guid, string> ContactAliases,
        Dictionary<Guid, string> ContactAvatars,
        string? LastServerUrl = null,
        UserPreferences? Preferences = null,
        HashSet<Guid>? PinnedChatIds = null);
}
