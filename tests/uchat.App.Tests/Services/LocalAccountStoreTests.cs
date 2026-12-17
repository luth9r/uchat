using Shouldly;
using uchat.App.Services;
using uchat.App.Tests.TestSupport;

namespace uchat.App.Tests;

public sealed class LocalAccountStoreTests
{
    private const int ShortPeerPrefixLength = 8;
    private const int HexColorLength = 7;

    [Theory]
    [InlineData("Alice", "A")]
    [InlineData("7even", "7")]
    [InlineData("Bob Shadow", "BS")]
    [InlineData("John Doe Smith", "JD")]
    [InlineData("  alice   bob  ", "AB")]
    [InlineData("", "?")]
    [InlineData("   ", "?")]
    public void GetInitials_ReturnsExpectedCharacters(string displayName, string expected)
    {
        LocalAccountStore.GetInitials(displayName).ShouldBe(expected);
    }

    [Fact]
    public void GetAvatarColorHex_ReturnsDeterministicHexColorForPeer()
    {
        var peerId = Guid.NewGuid();

        var first = LocalAccountStore.GetAvatarColorHex(peerId);
        var second = LocalAccountStore.GetAvatarColorHex(peerId);

        first.ShouldBe(second, "Avatar palette lookup should be deterministic per peer ID.");
        first.ShouldStartWith("#", Case.Sensitive, "Color value should be a CSS hex string.");
        first.Length.ShouldBe(HexColorLength, "Color string should follow #RRGGBB format.");
    }

    [Fact]
    public void Constructor_WhenProfileFileMissing_ReturnsEmptyDefaults()
    {
        using var tempDir = new TempDirectoryScope();
        var store = new LocalAccountStore(tempDir.FilePath("missing.json"));

        store.GetUserId().ShouldBeNull("Missing profile should not contain a user ID.");
        store.GetLastServerUrl().ShouldBeNull("Missing profile should not contain a server URL.");
    }

    [Fact]
    public void Constructor_WhenProfileJsonCorrupted_FallsBackToEmptyDefaults()
    {
        using var tempDir = new TempDirectoryScope();
        var profilePath = tempDir.FilePath("profile.json");
        File.WriteAllText(profilePath, "{ not valid json !!!");

        var store = new LocalAccountStore(profilePath);

        store.GetUserId().ShouldBeNull("Corrupted profile JSON should fall back to null user ID.");
        store.GetLastServerUrl().ShouldBeNull("Corrupted profile JSON should fall back to null server URL.");
    }

    [Fact]
    public void SaveUserId_PersistsAcrossReload()
    {
        using var tempDir = new TempDirectoryScope();
        var profilePath = tempDir.FilePath("profile.json");
        var userId = Guid.NewGuid();

        var store = new LocalAccountStore(profilePath);
        store.SaveUserId(userId);

        var reloaded = new LocalAccountStore(profilePath);
        reloaded.GetUserId().ShouldBe(userId);
    }

    [Fact]
    public void SaveLastServerUrl_TrimsAndPersistsAcrossReload()
    {
        using var tempDir = new TempDirectoryScope();
        var profilePath = tempDir.FilePath("profile.json");

        var store = new LocalAccountStore(profilePath);
        store.SaveLastServerUrl("  http://192.168.1.10:5000  ");

        var reloaded = new LocalAccountStore(profilePath);
        reloaded.GetLastServerUrl().ShouldBe("http://192.168.1.10:5000");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SaveLastServerUrl_NullOrWhitespace_ClearsPersistedUrl(string? clearedValue)
    {
        using var tempDir = new TempDirectoryScope();
        var profilePath = tempDir.FilePath("profile.json");

        var store = new LocalAccountStore(profilePath);
        store.SaveLastServerUrl("http://127.0.0.1:5000");
        store.SaveLastServerUrl(clearedValue);

        new LocalAccountStore(profilePath).GetLastServerUrl().ShouldBeNull();
    }

    [Fact]
    public void GetContactName_WithoutAlias_ReturnsExactShortPeerFallback()
    {
        using var tempDir = new TempDirectoryScope();
        var peerId = Guid.NewGuid();
        var store = new LocalAccountStore(tempDir.FilePath("profile.json"));
        var expected = $"Peer {peerId.ToString("N")[..ShortPeerPrefixLength]}";

        store.GetContactName(peerId).ShouldBe(expected);
    }

    [Fact]
    public void SetContactName_TrimsAndPersistsAcrossReload()
    {
        using var tempDir = new TempDirectoryScope();
        var profilePath = tempDir.FilePath("profile.json");
        var peerId = Guid.NewGuid();

        var store = new LocalAccountStore(profilePath);
        store.SetContactName(peerId, "  Alice  ");

        new LocalAccountStore(profilePath).GetContactName(peerId).ShouldBe("Alice");
    }

    [Fact]
    public void SetContactName_Whitespace_RemovesAliasAndRestoresFallback()
    {
        using var tempDir = new TempDirectoryScope();
        var profilePath = tempDir.FilePath("profile.json");
        var peerId = Guid.NewGuid();
        var expectedFallback = $"Peer {peerId.ToString("N")[..ShortPeerPrefixLength]}";

        var store = new LocalAccountStore(profilePath);
        store.SetContactName(peerId, "Alice");
        store.SetContactName(peerId, "   ");

        new LocalAccountStore(profilePath).GetContactName(peerId).ShouldBe(expectedFallback);
    }

    [Fact]
    public void GetContactAvatarPath_WhenReferencedFileMissing_ReturnsNull()
    {
        using var tempDir = new TempDirectoryScope();
        var peerId = Guid.NewGuid();
        var store = new LocalAccountStore(tempDir.FilePath("profile.json"));
        store.SetContactAvatarPath(peerId, tempDir.FilePath("nonexistent.png"));

        store.GetContactAvatarPath(peerId).ShouldBeNull();
    }

    [Fact]
    public async Task SaveContactAvatarAsync_AllowedExtension_CopiesExactBytesAndPersistsManagedPath()
    {
        using var tempDir = new TempDirectoryScope();
        var profilePath = tempDir.FilePath("profile.json");
        var peerId = Guid.NewGuid();
        byte[] expectedBytes = [1, 2, 3, 4];

        var store = new LocalAccountStore(profilePath);
        await using var stream = new MemoryStream(expectedBytes);
        var savedPath = await store.SaveContactAvatarAsync(peerId, stream, "photo.PNG");

        File.Exists(savedPath).ShouldBeTrue("Managed avatar file should exist on disk.");
        Path.GetExtension(savedPath).ShouldBe(".png", "Allowed extension should be normalized to lowercase.");
        (await File.ReadAllBytesAsync(savedPath)).ShouldBe(expectedBytes, "Saved avatar file should match input stream bytes.");
        new LocalAccountStore(profilePath).GetContactAvatarPath(peerId).ShouldBe(savedPath, "Avatar path should persist across store reloads.");
    }

    [Theory]
    [InlineData("avatar.exe")]
    [InlineData("noextension")]
    [InlineData(null)]
    public async Task SaveContactAvatarAsync_UnsupportedOrMissingExtension_UsesImgFallback(string? originalFileName)
    {
        using var tempDir = new TempDirectoryScope();
        var store = new LocalAccountStore(tempDir.FilePath("profile.json"));

        await using var stream = new MemoryStream([9, 8, 7]);
        var savedPath = await store.SaveContactAvatarAsync(Guid.NewGuid(), stream, originalFileName);

        Path.GetExtension(savedPath).ShouldBe(".img");
    }

    [Fact]
    public async Task SaveContactAvatarAsync_NullStream_ThrowsArgumentNullException()
    {
        using var tempDir = new TempDirectoryScope();
        var store = new LocalAccountStore(tempDir.FilePath("profile.json"));

        await Should.ThrowAsync<ArgumentNullException>(() =>
            store.SaveContactAvatarAsync(Guid.NewGuid(), null!, "avatar.png"));
    }

    [Fact]
    public async Task SaveContactAvatarAsync_ReplacingExistingManagedAvatar_DeletesPreviousFile()
    {
        using var tempDir = new TempDirectoryScope();
        var store = new LocalAccountStore(tempDir.FilePath("profile.json"));
        var peerId = Guid.NewGuid();

        await using var firstStream = new MemoryStream([1, 2, 3, 4]);
        var firstPath = await store.SaveContactAvatarAsync(peerId, firstStream, "first.png");

        await using var secondStream = new MemoryStream([5, 6, 7, 8]);
        var secondPath = await store.SaveContactAvatarAsync(peerId, secondStream, "second.jpg");

        File.Exists(firstPath).ShouldBeFalse("Replaced managed avatar file should be deleted.");
        File.Exists(secondPath).ShouldBeTrue("New managed avatar file should remain on disk.");
        store.GetContactAvatarPath(peerId).ShouldBe(secondPath, "Active avatar path should point to replacement file.");
    }

    [Fact]
    public async Task SetContactAvatarPath_ClearingManagedAvatar_DeletesManagedFileAndClearsPath()
    {
        using var tempDir = new TempDirectoryScope();
        var profilePath = tempDir.FilePath("profile.json");
        var store = new LocalAccountStore(profilePath);
        var peerId = Guid.NewGuid();

        await using var stream = new MemoryStream([1, 2, 3]);
        var managedPath = await store.SaveContactAvatarAsync(peerId, stream, "avatar.webp");

        store.SetContactAvatarPath(peerId, null);

        File.Exists(managedPath).ShouldBeFalse("Cleared managed avatar file should be deleted.");
        new LocalAccountStore(profilePath).GetContactAvatarPath(peerId).ShouldBeNull("Avatar path should be cleared across reloads.");
    }

    [Fact]
    public void SetContactAvatarPath_ClearingExternalAvatar_PreservesExternalFile()
    {
        using var tempDir = new TempDirectoryScope();
        var externalFile = tempDir.FilePath("external.png");
        File.WriteAllBytes(externalFile, [42]);
        var peerId = Guid.NewGuid();

        var store = new LocalAccountStore(tempDir.FilePath("profile.json"));
        store.SetContactAvatarPath(peerId, externalFile);
        store.SetContactAvatarPath(peerId, null);

        File.Exists(externalFile).ShouldBeTrue("External user files outside the managed avatars folder must not be deleted.");
        store.GetContactAvatarPath(peerId).ShouldBeNull("Contact avatar reference should still be cleared.");
    }
}
