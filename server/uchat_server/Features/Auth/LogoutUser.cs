using System.Security.Claims;
using FluentValidation;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Networking;
using Wolverine;

namespace uchat_server.Features.Auth;

public static class LogoutUser
{
    public sealed record Command(Guid UserId);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.UserId).NotEmpty();
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Auth.Logout, async (
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result>(new Command(user.GetUserId()), ct);
                return result.ToHttpResult();
            })
            .RequireAuthorization()
            .WithName(nameof(LogoutUser))
            .WithTags("Auth")
            .WithSummary("Log out user")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}

public static class LogoutUserHandler
{
    public static async Task<Result> Handle(
        LogoutUser.Command command,
        ISessionStore sessionStore,
        IPushNotifier notifier,
        CancellationToken cancellationToken)
    {
        sessionStore.RevokeSession(command.UserId);
        await notifier.DisconnectUserAsync(command.UserId, cancellationToken);
        return Result.Success();
    }
}
