using Microsoft.Extensions.Configuration;

namespace uchat_blob;

public sealed class LocalFileBlobStore : IBlobStore
{
    public LocalFileBlobStore(IConfiguration configuration)
    {
    }
    public Task SaveAsync(Guid blobId, Stream content, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public Task<Stream?> OpenReadAsync(Guid blobId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public Task DeleteAsync(Guid blobId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();

    public Task<bool> ExistsAsync(Guid blobId, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
