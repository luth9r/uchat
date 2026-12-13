using Microsoft.Extensions.Configuration;

namespace uchat_blob;

public sealed class HmacBlobUrlSigner : IBlobUrlSigner
{
    public HmacBlobUrlSigner(IConfiguration configuration, TimeProvider timeProvider)
    {
    }
    public BlobPresignedUrl CreateUploadUrl(Guid blobId, long maxSizeBytes, TimeSpan ttl) =>
        throw new NotImplementedException();

    public BlobPresignedUrl CreateDownloadUrl(Guid blobId, TimeSpan ttl) =>
        throw new NotImplementedException();

    public bool ValidateUploadSignature(Guid blobId, long exp, long maxSizeBytes, string signature) =>
        throw new NotImplementedException();

    public bool ValidateDownloadSignature(Guid blobId, long exp, string signature) =>
        throw new NotImplementedException();
}
