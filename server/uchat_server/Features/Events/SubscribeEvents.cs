using System.Security.Claims;
using uchat.Contracts;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Networking;

namespace uchat_server.Features.Events;

public static class SubscribeEvents
{
    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapGet(ApiRoutes.Events.Stream, (
                ClaimsPrincipal user,
                HttpContext context,
                SsePushNotifier notifier,
                CancellationToken ct) =>
                Task.FromException<IResult>(new NotImplementedException()))
            .RequireAuthorization()
            .WithName(nameof(SubscribeEvents))
            .WithTags("Events")
            .WithSummary("Subscribe to SSE stream")
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}
