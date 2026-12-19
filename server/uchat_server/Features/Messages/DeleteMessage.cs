using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Messages;

public static class DeleteMessage
{
    public sealed record Command(Guid MessageId, Guid ActorUserId);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.MessageId).NotEmpty();
            RuleFor(x => x.ActorUserId).NotEmpty();
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapDelete(ApiRoutes.Messages.ByIdPattern, async (
                Guid messageId,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result>(new Command(messageId, user.GetUserId()), ct);
                return result.ToHttpResult();
            })
            .RequireAuthorization()
            .WithName(nameof(DeleteMessage))
            .WithTags("Messages")
            .WithSummary("Delete message")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

public static class DeleteMessageHandler
{
    public static async Task<Result> Handle(
        DeleteMessage.Command command,
        AppDbContext db,
        IAttachmentStore attachmentStore,
        CancellationToken cancellationToken)
    {
        var message = await db.FindMessageByIdAsync(command.MessageId, cancellationToken);
        if (message is null)
        {
            return MessageErrors.NotFound;
        }

        var attachmentId = message.AttachmentId;
        var deleteResult = message.Delete(command.ActorUserId);
        if (deleteResult.IsFailure)
        {
            return deleteResult;
        }

        await db.SaveChangesAsync(cancellationToken);

        if (attachmentId.HasValue)
        {
            await db.Attachments
                .Where(a => a.Id == attachmentId.Value)
                .ExecuteDeleteAsync(cancellationToken);
            await attachmentStore.DeleteAsync(attachmentId.Value, cancellationToken);
        }

        return Result.Success();
    }
}
