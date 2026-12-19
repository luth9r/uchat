using System.Security.Claims;
using FluentValidation;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Networking;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Users;

public static class ChangePassword
{
    public sealed record Command(
        Guid UserId,
        string CurrentClientAuthHash,
        string NewClientAuthHash,
        string NewEncryptedPrivateKey);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.CurrentClientAuthHash).NotEmpty();
            RuleFor(x => x.NewClientAuthHash).ValidClientAuthHash();
            RuleFor(x => x.NewEncryptedPrivateKey)
                .NotEmpty()
                .MaximumLength(DomainConstraints.EncryptedPrivateKeyMaxLength);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPut(ApiRoutes.Users.ChangePassword, async (
                ChangePasswordRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(
                    user.GetUserId(),
                    request.CurrentClientAuthHash,
                    request.NewClientAuthHash,
                    request.NewEncryptedPrivateKey);

                var result = await bus.InvokeAsync<Result<ChangePasswordResponse>>(command, ct);
                return result.ToHttpResult(Results.Ok);
            })
            .RequireAuthorization()
            .WithName(nameof(ChangePassword))
            .WithTags("Users")
            .WithSummary("Change password")
            .Produces<ChangePasswordResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}

public static class ChangePasswordHandler
{
    public static async Task<Result<ChangePasswordResponse>> Handle(
        ChangePassword.Command command,
        AppDbContext db,
        ISessionStore sessionStore,
        IPasswordHasher passwordHasher,
        IPushNotifier notifier,
        CancellationToken cancellationToken)
    {
        var user = await db.FindUserByIdAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        if (!passwordHasher.Verify(command.CurrentClientAuthHash, user.PasswordHash))
        {
            return UserErrors.InvalidCredentials;
        }

        var newServerPasswordHash = passwordHasher.Hash(command.NewClientAuthHash);
        var changeResult = user.ChangePassword(newServerPasswordHash, command.NewEncryptedPrivateKey);
        if (changeResult.IsFailure)
        {
            return changeResult.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        await notifier.DisconnectUserAsync(user.Id, cancellationToken);
        var newSessionToken = sessionStore.IssueSession(user.Id);

        return new ChangePasswordResponse(newSessionToken);
    }
}
