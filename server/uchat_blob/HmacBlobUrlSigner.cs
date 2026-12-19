using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace uchat_blob;

public sealed class HmacBlobUrlSigner : IBlobUrlSigner
{
    private readonly byte[] _signingKey;
    private readonly string _baseUrl;
    private readonly TimeProvider _timeProvider;

    public HmacBlobUrlSigner(IConfiguration configuration, TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        var configuredKey = configuration["Blob:SigningKey"];
        _signingKey = string.IsNullOrWhiteSpace(configuredKey)
            ? RandomNumberGenerator.GetBytes(32)
            : Encoding.UTF8.GetBytes(configuredKey);

        _baseUrl = (configuration["Blob:PublicBaseUrl"] ?? string.Empty).TrimEnd('/');
    }

    public BlobPresignedUrl CreateUploadUrl(Guid blobId, long maxSizeBytes, TimeSpan ttl)
    {
        var expiresAt = _timeProvider.GetUtcNow().Add(ttl);
        var exp = expiresAt.ToUnixTimeSeconds();
        var sig = ComputeSignature($"upload:{blobId:N}:{exp}:{maxSizeBytes}");
        var url = $"{_baseUrl}/blob/upload/{blobId}?exp={exp}&maxBytes={maxSizeBytes}&sig={sig}";
        return new BlobPresignedUrl(url, expiresAt.UtcDateTime);
    }

    public BlobPresignedUrl CreateDownloadUrl(Guid blobId, TimeSpan ttl)
    {
        var expiresAt = _timeProvider.GetUtcNow().Add(ttl);
        var exp = expiresAt.ToUnixTimeSeconds();
        var sig = ComputeSignature($"download:{blobId:N}:{exp}");
        var url = $"{_baseUrl}/blob/download/{blobId}?exp={exp}&sig={sig}";
        return new BlobPresignedUrl(url, expiresAt.UtcDateTime);
    }

    public bool ValidateUploadSignature(Guid blobId, long exp, long maxSizeBytes, string signature)
    {
        if (maxSizeBytes <= 0 || IsExpired(exp))
        {
            return false;
        }

        return VerifySignature($"upload:{blobId:N}:{exp}:{maxSizeBytes}", signature);
    }

    public bool ValidateDownloadSignature(Guid blobId, long exp, string signature)
    {
        if (IsExpired(exp))
        {
            return false;
        }

        return VerifySignature($"download:{blobId:N}:{exp}", signature);
    }

    private bool IsExpired(long exp) =>
        _timeProvider.GetUtcNow().ToUnixTimeSeconds() > exp;

    private string ComputeSignature(string payload)
    {
        var bytes = Encoding.UTF8.GetBytes(payload);
        var hash = HMACSHA256.HashData(_signingKey, bytes);
        return Convert.ToHexStringLower(hash);
    }

    private bool VerifySignature(string payload, string providedSignature)
    {
        if (string.IsNullOrWhiteSpace(providedSignature))
        {
            return false;
        }

        var expectedHex = ComputeSignature(payload);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedHex);
        var actualBytes = Encoding.UTF8.GetBytes(providedSignature.Trim().ToLowerInvariant());

        return expectedBytes.Length == actualBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }
}
