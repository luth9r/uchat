using Microsoft.Extensions.Configuration;
using NSubstitute;
using Shouldly;
using uchat_blob;

namespace uchat_server.Tests.Blob;

public sealed class HmacBlobUrlSignerTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 13, 20, 0, 0, TimeSpan.Zero);

    private static (HmacBlobUrlSigner Signer, TimeProvider TimeProvider) CreateSigner(string? publicBaseUrl = null)
    {
        var timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(FixedNow);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Blob:SigningKey"] = "test-signing-key-with-sufficient-entropy-for-hmac",
                ["Blob:PublicBaseUrl"] = publicBaseUrl,
            })
            .Build();

        return (new HmacBlobUrlSigner(config, timeProvider), timeProvider);
    }

    [Fact]
    public void CreateAndValidateUploadUrl_WhenWithinTtl_Succeeds()
    {
        var (signer, _) = CreateSigner();
        var blobId = Guid.NewGuid();
        var ttl = TimeSpan.FromMinutes(5);

        var presigned = signer.CreateUploadUrl(blobId, 1024, ttl);
        var exp = FixedNow.Add(ttl).ToUnixTimeSeconds();
        var sig = ExtractQueryParam(presigned.Url, "sig");

        presigned.ExpiresAtUtc.ShouldBe(FixedNow.Add(ttl).UtcDateTime);
        signer.ValidateUploadSignature(blobId, exp, 1024, sig).ShouldBeTrue();
        signer.ValidateUploadSignature(blobId, exp, 1024, sig.ToUpperInvariant()).ShouldBeTrue();
    }

    [Fact]
    public void ValidateUploadSignature_WhenExpiredOrTampered_ReturnsFalse()
    {
        var (signer, timeProvider) = CreateSigner();
        var blobId = Guid.NewGuid();
        var ttl = TimeSpan.FromMinutes(5);

        var presigned = signer.CreateUploadUrl(blobId, 1024, ttl);
        var exp = FixedNow.Add(ttl).ToUnixTimeSeconds();
        var sig = ExtractQueryParam(presigned.Url, "sig");

        signer.ValidateUploadSignature(Guid.NewGuid(), exp, 1024, sig).ShouldBeFalse();
        signer.ValidateUploadSignature(blobId, exp, 2048, sig).ShouldBeFalse();
        signer.ValidateUploadSignature(blobId, exp, 0, sig).ShouldBeFalse();
        signer.ValidateUploadSignature(blobId, exp, 1024, string.Empty).ShouldBeFalse();
        signer.ValidateUploadSignature(blobId, exp, 1024, "bad-sig").ShouldBeFalse();

        timeProvider.GetUtcNow().Returns(FixedNow.Add(ttl).AddSeconds(1));
        signer.ValidateUploadSignature(blobId, exp, 1024, sig).ShouldBeFalse();
    }

    [Fact]
    public void CreateAndValidateDownloadUrl_WithPublicBaseUrl_TrimsTrailingSlashAndValidates()
    {
        var (signer, timeProvider) = CreateSigner("https://blob.uchat.local/");
        var blobId = Guid.NewGuid();
        var ttl = TimeSpan.FromMinutes(10);

        var presigned = signer.CreateDownloadUrl(blobId, ttl);
        var exp = FixedNow.Add(ttl).ToUnixTimeSeconds();
        var sig = ExtractQueryParam(presigned.Url, "sig");

        presigned.Url.ShouldStartWith($"https://blob.uchat.local/blob/download/{blobId}?");
        signer.ValidateDownloadSignature(blobId, exp, sig).ShouldBeTrue();
        signer.ValidateDownloadSignature(Guid.NewGuid(), exp, sig).ShouldBeFalse();

        timeProvider.GetUtcNow().Returns(FixedNow.Add(ttl).AddSeconds(1));
        signer.ValidateDownloadSignature(blobId, exp, sig).ShouldBeFalse();
    }

    [Fact]
    public void CreateAndValidate_WithoutConfiguredSigningKey_UsesGeneratedProcessKey()
    {
        var timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(FixedNow);
        var emptyConfig = new ConfigurationBuilder().Build();
        var signer = new HmacBlobUrlSigner(emptyConfig, timeProvider);
        var blobId = Guid.NewGuid();
        var ttl = TimeSpan.FromMinutes(5);

        var presigned = signer.CreateDownloadUrl(blobId, ttl);
        var exp = FixedNow.Add(ttl).ToUnixTimeSeconds();
        var sig = ExtractQueryParam(presigned.Url, "sig");

        signer.ValidateDownloadSignature(blobId, exp, sig).ShouldBeTrue();
    }

    private static string ExtractQueryParam(string url, string key)
    {
        var query = url.Split('?')[1];
        foreach (var pair in query.Split('&'))
        {
            var parts = pair.Split('=', 2);
            if (parts[0] == key)
            {
                return parts[1];
            }
        }

        throw new InvalidOperationException($"Query parameter '{key}' not found in '{url}'.");
    }
}
