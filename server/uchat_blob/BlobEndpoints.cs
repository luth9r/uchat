using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace uchat_blob;

public static class BlobEndpoints
{
    public static IEndpointRouteBuilder MapUchatBlobEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut("/blob/upload/{blobId:guid}", (
            Guid blobId,
            [FromQuery] long exp,
            [FromQuery] long maxBytes,
            [FromQuery] string sig,
            HttpRequest request,
            IBlobUrlSigner signer,
            IBlobStore blobStore,
            CancellationToken ct) =>
            Task.FromException<IResult>(new NotImplementedException()))
        .AllowAnonymous()
        .WithMetadata(new RequestSizeLimitAttribute(51L * 1024 * 1024))
        .WithName("BlobUpload")
        .WithTags("Blob")
        .WithSummary("Direct pre-signed binary upload to uchat_blob");

        app.MapGet("/blob/download/{blobId:guid}", (
            Guid blobId,
            [FromQuery] long exp,
            [FromQuery] string sig,
            IBlobUrlSigner signer,
            IBlobStore blobStore,
            CancellationToken ct) =>
            Task.FromException<IResult>(new NotImplementedException()))
        .AllowAnonymous()
        .WithName("BlobDownload")
        .WithTags("Blob")
        .WithSummary("Direct pre-signed binary download from uchat_blob (supports HTTP Range)");

        return app;
    }
}
