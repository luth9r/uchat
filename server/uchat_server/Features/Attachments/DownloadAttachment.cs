using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_blob;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Common;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Attachments;

public static class DownloadAttachment
{
    public static readonly TimeSpan DownloadUrlTtl = TimeSpan.FromMinutes(10);

    public sealed record Query(Guid AttachmentId, Guid UserId);

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.AttachmentId).NotEmpty();
            RuleFor(x => x.UserId).NotEmpty();
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapGet(ApiRoutes.Attachments.ByIdPattern, async (
                Guid attachmentId,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result<GetAttachmentDownloadUrlResponse>>(
                    new Query(attachmentId, user.GetUserId()),
                    ct);

                return result.ToHttpResult(Results.Ok);
            })
            .RequireAuthorization()
            .WithName(nameof(DownloadAttachment))
            .WithTags("Attachments")
            .WithSummary("Get a pre-signed download URL for an encrypted media attachment")
            .Produces<GetAttachmentDownloadUrlResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

public static class DownloadAttachmentHandler
{
    public static async Task<Result<GetAttachmentDownloadUrlResponse>> Handle(
        DownloadAttachment.Query query,
        AppDbContext db,
        IAttachmentStore attachmentStore,
        IBlobUrlSigner urlSigner,
        CancellationToken cancellationToken)
    {
        var attachment = await db.Attachments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == query.AttachmentId, cancellationToken);

        if (attachment is null)
        {
            return AttachmentErrors.NotFound;
        }

        if (!await db.IsChatMemberAsync(attachment.ChatId, query.UserId, cancellationToken))
        {
            return AttachmentErrors.NotChatMember;
        }

        if (!await attachmentStore.ExistsAsync(attachment.Id, cancellationToken))
        {
            return AttachmentErrors.NotFound;
        }

        var presigned = urlSigner.CreateDownloadUrl(attachment.Id, DownloadAttachment.DownloadUrlTtl);

        return new GetAttachmentDownloadUrlResponse(
            attachment.Id,
            presigned.Url,
            attachment.SizeBytes,
            attachment.ContentType,
            presigned.ExpiresAtUtc);
    }
}
