using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Chats;
using uchat_server.Domain.Common;
using uchat_server.Domain.Invites;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Networking;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Invites;

public static class AcceptChatInvite
{
    public sealed record Command(Guid ConsumerUserId, string Code);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.ConsumerUserId).NotEmpty();
            RuleFor(x => x.Code)
                .NotEmpty()
                .MaximumLength(DomainConstraints.InviteCodeMaxLength);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Invites.Accept, async (
                AcceptChatInviteRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(user.GetUserId(), request.Code);
                var result = await bus.InvokeAsync<Result<AcceptChatInviteResponse>>(command, ct);
                return result.ToHttpResult(value =>
                    Results.Created($"/api/chats/{value.ChatId}", value));
            })
            .RequireAuthorization()
            .WithName(nameof(AcceptChatInvite))
            .WithTags("Invites")
            .WithSummary("Accept chat invite")
            .Produces<AcceptChatInviteResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

public static class AcceptChatInviteHandler
{
    public static Task<Result<AcceptChatInviteResponse>> Handle(
        AcceptChatInvite.Command command,
        AppDbContext db,
        IInviteStore inviteStore,
        IPushNotifier notifier,
        TimeProvider timeProvider,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
