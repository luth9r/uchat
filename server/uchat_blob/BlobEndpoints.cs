using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using uchat.Contracts;

namespace uchat_blob;

public static class BlobEndpoints
{
    public static IEndpointRouteBuilder MapUchatBlobEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut("/blob/upload/{blobId:guid}", async (
            Guid blobId,
            [FromQuery] long exp,
            [FromQuery] long maxBytes,
            [FromQuery] string sig,
            HttpRequest request,
            IBlobUrlSigner signer,
            IBlobStore blobStore,
            CancellationToken ct) =>
        {
            if (!signer.ValidateUploadSignature(blobId, exp, maxBytes, sig))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: "Invalid or expired upload signature.");
            }

            if (request.ContentLength.HasValue && request.ContentLength.Value > maxBytes)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status413PayloadTooLarge,
                    title: "Payload Too Large",
                    detail: $"Payload exceeds maximum allowed size of {maxBytes} bytes.");
            }

            await using var tempBuffer = new MemoryStream();
            var buffer = new byte[81920];
            long totalRead = 0;

            while (true)
            {
                var read = await request.Body.ReadAsync(buffer, ct);
                if (read == 0)
                {
                    break;
                }

                totalRead += read;
                if (totalRead > maxBytes)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status413PayloadTooLarge,
                        title: "Payload Too Large",
                        detail: $"Payload exceeds maximum allowed size of {maxBytes} bytes.");
                }

                await tempBuffer.WriteAsync(buffer.AsMemory(0, read), ct);
            }

            if (totalRead == 0)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Bad Request",
                    detail: "Upload body must not be empty.");
            }

            tempBuffer.Position = 0;
            await blobStore.SaveAsync(blobId, tempBuffer, ct);
            return Results.NoContent();
        })
        .AllowAnonymous()
        .WithMetadata(new RequestSizeLimitAttribute(ProtocolLimits.BlobUploadRequestMaxBytes))
        .WithName("BlobUpload")
        .WithTags("Blob")
        .WithSummary("Direct pre-signed binary upload to uchat_blob");

        app.MapGet("/blob/download/{blobId:guid}", async (
            Guid blobId,
            [FromQuery] long exp,
            [FromQuery] string sig,
            IBlobUrlSigner signer,
            IBlobStore blobStore,
            CancellationToken ct) =>
        {
            if (!signer.ValidateDownloadSignature(blobId, exp, sig))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: "Invalid or expired download signature.");
            }

            var stream = await blobStore.OpenReadAsync(blobId, ct);
            if (stream is null)
            {
                return Results.NotFound();
            }

            return Results.Stream(stream, "application/octet-stream", enableRangeProcessing: true);
        })
        .AllowAnonymous()
        .WithName("BlobDownload")
        .WithTags("Blob")
        .WithSummary("Direct pre-signed binary download from uchat_blob (supports HTTP Range)");

        return app;
    }
}
