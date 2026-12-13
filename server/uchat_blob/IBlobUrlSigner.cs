namespace uchat_blob;

public sealed record BlobPresignedUrl(string Url, DateTime ExpiresAtUtc);

public interface IBlobUrlSigner
{
    BlobPresignedUrl CreateUploadUrl(Guid blobId, long maxSizeBytes, TimeSpan ttl);
    BlobPresignedUrl CreateDownloadUrl(Guid blobId, TimeSpan ttl);
    bool ValidateUploadSignature(Guid blobId, long exp, long maxSizeBytes, string signature);
    bool ValidateDownloadSignature(Guid blobId, long exp, string signature);
}
