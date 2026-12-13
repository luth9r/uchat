namespace uchat_blob;

public interface IBlobStore
{
    Task SaveAsync(Guid blobId, Stream content, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadAsync(Guid blobId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid blobId, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid blobId, CancellationToken cancellationToken = default);
}
