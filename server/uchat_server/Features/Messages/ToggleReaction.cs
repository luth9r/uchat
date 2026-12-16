using System.Security.Claims;
using FluentValidation;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Messages;

public static class ToggleReaction
{
    public sealed record Command(Guid MessageId, Guid ActorUserId, string Emoji);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.MessageId).NotEmpty();
            RuleFor(x => x.ActorUserId).NotEmpty();
            RuleFor(x => x.Emoji)
                .NotEmpty()
                .MaximumLength(16);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Messages.ReactionsPattern, async (
                Guid messageId,
                ToggleReactionRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(messageId, user.GetUserId(), request.Emoji);
                var result = await bus.InvokeAsync<Result<ToggleReactionResponse>>(command, ct);
                return result.ToHttpResult(Results.Ok);
            })
            .RequireAuthorization()
            .WithName(nameof(ToggleReaction))
            .WithTags("Messages")
            .WithSummary("Toggle reaction on a message")
            .Produces<ToggleReactionResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

public static class ToggleReactionHandler
{
    public static Task<Result<ToggleReactionResponse>> Handle(
        ToggleReaction.Command command,
        AppDbContext db,
        TimeProvider timeProvider,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
