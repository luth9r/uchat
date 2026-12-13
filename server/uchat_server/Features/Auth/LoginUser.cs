using FluentValidation;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Networking;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Auth;

public static class LoginUser
{
    public sealed record Command(Guid UserId, string ClientAuthHash);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.ClientAuthHash).NotEmpty();
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Auth.Login, async (
                LoginRequest request,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result<AuthResponse>>(
                    new Command(request.UserId, request.ClientAuthHash),
                    ct);
                return result.ToHttpResult(Results.Ok);
            })
            .WithName(nameof(LoginUser))
            .WithTags("Auth")
            .WithSummary("Log in user")
            .Produces<AuthResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}

public static class LoginUserHandler
{
    public static async Task<Result<AuthResponse>> Handle(
        LoginUser.Command command,
        AppDbContext db,
        ISessionStore sessionStore,
        IPasswordHasher passwordHasher,
        IPushNotifier notifier,
        CancellationToken cancellationToken)
    {
        var user = await db.FindUserByIdAsync(command.UserId, cancellationToken);
        if (user is null || !passwordHasher.Verify(command.ClientAuthHash, user.PasswordHash))
        {
            return UserErrors.InvalidCredentials;
        }

        await notifier.DisconnectUserAsync(user.Id, cancellationToken);
        var newSessionToken = sessionStore.IssueSession(user.Id);

        return new AuthResponse(
            user.Id,
            newSessionToken,
            user.PublicKey,
            user.EncryptedPrivateKey);
    }
}
