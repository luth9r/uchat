using System.Security.Claims;
using uchat.Contracts;
using uchat_server.Domain.Invites;
using uchat_server.Infrastructure.Http;

namespace uchat_server.Features.Invites;

public static class GetInviteQuota
{
    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapGet(ApiRoutes.Invites.Quota, (
                ClaimsPrincipal user,
                IInviteStore inviteStore,
                IConfiguration configuration,
                TimeProvider timeProvider) =>
                Task.FromException<IResult>(new NotImplementedException()))
            .RequireAuthorization()
            .WithName(nameof(GetInviteQuota))
            .WithTags("Invites")
            .WithSummary("Get remaining daily registration invite quota for the current user")
            .Produces<InviteQuotaResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}
