using uchat_blob;
using uchat_server.Domain.Attachments;

namespace uchat_server.Infrastructure.Persistence;

internal sealed class BlobAttachmentStore(IBlobStore blobStore) : IAttachmentStore
{
    public Task SaveAsync(Guid attachmentId, Stream content, CancellationToken cancellationToken = default) =>
        blobStore.SaveAsync(attachmentId, content, cancellationToken);

    public Task<Stream?> OpenReadAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
        blobStore.OpenReadAsync(attachmentId, cancellationToken);

    public Task DeleteAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
        blobStore.DeleteAsync(attachmentId, cancellationToken);

    public Task<bool> ExistsAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
        blobStore.ExistsAsync(attachmentId, cancellationToken);
}
