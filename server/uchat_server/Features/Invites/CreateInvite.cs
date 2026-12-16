using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Invites;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Invites;

public static class CreateInvite
{
    public sealed record Command(Guid IssuerUserId, InviteType Type, int TtlMinutes = 1440);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.IssuerUserId).NotEmpty();
            RuleFor(x => x.TtlMinutes).InclusiveBetween(1, 10080);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Invites.Create, async (
                CreateInviteRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(user.GetUserId(), request.Type, request.TtlMinutes);
                var result = await bus.InvokeAsync<Result<CreateInviteResponse>>(command, ct);
                return result.ToHttpResult(value =>
                    Results.Created($"/api/invites/{value.InviteId}", value));
            })
            .RequireAuthorization()
            .WithName(nameof(CreateInvite))
            .WithTags("Invites")
            .WithSummary("Create invite")
            .Produces<CreateInviteResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

public static class CreateInviteHandler
{
    public const int DefaultDailyRegistrationLimit = 3;

    public static Task<Result<CreateInviteResponse>> Handle(
        CreateInvite.Command command,
        AppDbContext db,
        IInviteStore inviteStore,
        IConfiguration configuration,
        TimeProvider timeProvider,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
