namespace uchat_server.Domain.Attachments;

public interface IAttachmentStore
{
    Task SaveAsync(Guid attachmentId, Stream content, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadAsync(Guid attachmentId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid attachmentId, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid attachmentId, CancellationToken cancellationToken = default);
}
