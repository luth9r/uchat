using Microsoft.Extensions.Configuration;

namespace uchat_blob;

public sealed class LocalFileBlobStore : IBlobStore
{
    private readonly string _rootPath;

    public LocalFileBlobStore(IConfiguration configuration)
    {
        _rootPath = configuration["Attachments:StoragePath"]
            ?? Path.Combine(AppContext.BaseDirectory, "attachments");
        Directory.CreateDirectory(_rootPath);
    }

    public async Task SaveAsync(Guid blobId, Stream content, CancellationToken cancellationToken = default)
    {
        var path = GetPath(blobId);
        await using var fileStream = new FileStream(
            path,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);
        await content.CopyToAsync(fileStream, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(Guid blobId, CancellationToken cancellationToken = default)
    {
        var path = GetPath(blobId);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);

        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(Guid blobId, CancellationToken cancellationToken = default)
    {
        var path = GetPath(blobId);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(Guid blobId, CancellationToken cancellationToken = default) =>
        Task.FromResult(File.Exists(GetPath(blobId)));

    private string GetPath(Guid blobId) =>
        Path.Combine(_rootPath, $"{blobId:N}.bin");
}
