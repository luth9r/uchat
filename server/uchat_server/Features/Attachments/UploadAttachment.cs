using System.Security.Claims;
using FluentValidation;
using uchat.Contracts;
using uchat_blob;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Common;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Attachments;

public static class UploadAttachment
{
    public static readonly TimeSpan UploadUrlTtl = TimeSpan.FromMinutes(5);

    public sealed record Command(
        Guid ChatId,
        Guid UploaderId,
        long SizeBytes,
        string ContentType);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.ChatId).NotEmpty();
            RuleFor(x => x.UploaderId).NotEmpty();
            RuleFor(x => x.SizeBytes).GreaterThan(0).LessThanOrEqualTo(DomainConstraints.AttachmentMaxBytes);
            RuleFor(x => x.ContentType)
                .NotEmpty()
                .MaximumLength(DomainConstraints.AttachmentContentTypeMaxLength);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Chats.AttachmentsPattern, async (
                Guid chatId,
                RequestAttachmentUploadRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var contentType = string.IsNullOrWhiteSpace(request.ContentType)
                    ? "application/octet-stream"
                    : request.ContentType;

                var command = new Command(chatId, user.GetUserId(), request.SizeBytes, contentType);
                var result = await bus.InvokeAsync<Result<RequestAttachmentUploadResponse>>(command, ct);

                return result.ToHttpResult(value =>
                    Results.Created(ApiRoutes.Attachments.ById(value.AttachmentId), value));
            })
            .RequireAuthorization()
            .WithName(nameof(UploadAttachment))
            .WithTags("Attachments")
            .WithSummary("Request a pre-signed upload URL for an encrypted media attachment")
            .Produces<RequestAttachmentUploadResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}

public static class UploadAttachmentHandler
{
    public static async Task<Result<RequestAttachmentUploadResponse>> Handle(
        UploadAttachment.Command command,
        AppDbContext db,
        IBlobUrlSigner urlSigner,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (!await db.IsChatMemberAsync(command.ChatId, command.UploaderId, cancellationToken))
        {
            return AttachmentErrors.NotChatMember;
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var attachmentResult = Attachment.Create(
            command.ChatId,
            command.UploaderId,
            command.SizeBytes,
            command.ContentType,
            utcNow);

        if (attachmentResult.IsFailure)
        {
            return attachmentResult.Error;
        }

        var attachment = attachmentResult.Value;
        db.Attachments.Add(attachment);
        await db.SaveChangesAsync(cancellationToken);

        var presigned = urlSigner.CreateUploadUrl(
            attachment.Id,
            attachment.SizeBytes,
            UploadAttachment.UploadUrlTtl);

        return new RequestAttachmentUploadResponse(
            attachment.Id,
            presigned.Url,
            presigned.ExpiresAtUtc);
    }
}
