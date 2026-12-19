using Microsoft.Extensions.Configuration;
using Shouldly;
using uchat_blob;

namespace uchat_server.Tests.Blob;

public sealed class LocalFileBlobStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"uchat_blob_unit_{Guid.NewGuid():N}");
    private readonly LocalFileBlobStore _store;

    public LocalFileBlobStoreTests()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Attachments:StoragePath"] = _tempDir,
            })
            .Build();

        _store = new LocalFileBlobStore(config);
    }

    [Fact]
    public async Task SaveExistsOpenReadAndDelete_Lifecycle_Works()
    {
        var blobId = Guid.NewGuid();
        var data = "binary-encrypted-blob-payload"u8.ToArray();

        (await _store.ExistsAsync(blobId)).ShouldBeFalse();
        (await _store.OpenReadAsync(blobId)).ShouldBeNull();

        await using (var input = new MemoryStream(data))
        {
            await _store.SaveAsync(blobId, input);
        }

        (await _store.ExistsAsync(blobId)).ShouldBeTrue();

        await using (var readStream = await _store.OpenReadAsync(blobId))
        {
            readStream.ShouldNotBeNull();
            using var copy = new MemoryStream();
            await readStream.CopyToAsync(copy);
            copy.ToArray().ShouldBe(data);
        }

        await _store.DeleteAsync(blobId);
        (await _store.ExistsAsync(blobId)).ShouldBeFalse();
        (await _store.OpenReadAsync(blobId)).ShouldBeNull();

        // Deleting a missing blob is idempotent
        await _store.DeleteAsync(blobId);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
