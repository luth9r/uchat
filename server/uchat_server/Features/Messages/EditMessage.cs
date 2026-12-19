using System.Security.Claims;
using FluentValidation;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Messages;

public static class EditMessage
{
    public sealed record Command(Guid MessageId, Guid ActorUserId, string NewContent);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.MessageId).NotEmpty();
            RuleFor(x => x.ActorUserId).NotEmpty();
            RuleFor(x => x.NewContent)
                .NotEmpty()
                .MaximumLength(DomainConstraints.MessageMaxLength);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPut(ApiRoutes.Messages.ByIdPattern, async (
                Guid messageId,
                EditMessageRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(messageId, user.GetUserId(), request.NewContent);
                var result = await bus.InvokeAsync<Result>(command, ct);
                return result.ToHttpResult();
            })
            .RequireAuthorization()
            .WithName(nameof(EditMessage))
            .WithTags("Messages")
            .WithSummary("Edit message")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

public static class EditMessageHandler
{
    public static async Task<Result> Handle(
        EditMessage.Command command,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var message = await db.FindMessageByIdAsync(command.MessageId, cancellationToken);
        if (message is null)
        {
            return MessageErrors.NotFound;
        }

        var editResult = message.Edit(command.NewContent, command.ActorUserId);
        if (editResult.IsFailure)
        {
            return editResult;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
