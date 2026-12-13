using FluentValidation;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Invites;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Auth;

public static class RegisterUser
{
    public sealed record Command(
        string InviteCode,
        string ClientAuthHash,
        string PublicKey,
        string EncryptedPrivateKey);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.InviteCode)
                .NotEmpty()
                .MaximumLength(DomainConstraints.InviteCodeMaxLength);
            RuleFor(x => x.ClientAuthHash).ValidClientAuthHash();
            RuleFor(x => x.PublicKey)
                .NotEmpty()
                .MaximumLength(DomainConstraints.PublicKeyMaxLength);
            RuleFor(x => x.EncryptedPrivateKey)
                .NotEmpty()
                .MaximumLength(DomainConstraints.EncryptedPrivateKeyMaxLength);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Auth.Register, async (
                RegisterRequest request,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(
                    request.InviteCode,
                    request.ClientAuthHash,
                    request.PublicKey,
                    request.EncryptedPrivateKey);
                var result = await bus.InvokeAsync<Result<AuthResponse>>(command, ct);
                return result.ToHttpResult(value =>
                    Results.Created($"/api/users/{value.UserId}", value));
            })
            .WithName(nameof(RegisterUser))
            .WithTags("Auth")
            .WithSummary("Register user")
            .Produces<AuthResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

public static class RegisterUserHandler
{
    public static async Task<Result<AuthResponse>> Handle(
        RegisterUser.Command command,
        AppDbContext db,
        IInviteStore inviteStore,
        ISessionStore sessionStore,
        IPasswordHasher passwordHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var serverPasswordHash = passwordHasher.Hash(command.ClientAuthHash);
        var userResult = User.Create(
            serverPasswordHash,
            command.PublicKey,
            command.EncryptedPrivateKey);

        if (userResult.IsFailure)
        {
            return userResult.Error;
        }

        var user = userResult.Value;
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var consumeResult = inviteStore.TryConsume(
            command.InviteCode,
            InviteType.Registration,
            user.Id,
            utcNow);

        if (consumeResult.IsFailure)
        {
            return consumeResult.Error;
        }

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        var sessionToken = sessionStore.IssueSession(user.Id);

        return new AuthResponse(
            user.Id,
            sessionToken,
            user.PublicKey,
            user.EncryptedPrivateKey);
    }
}
