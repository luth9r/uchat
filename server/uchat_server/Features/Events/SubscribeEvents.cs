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
            app.MapGet(ApiRoutes.Events.Stream, async (
                ClaimsPrincipal user,
                HttpContext context,
                SsePushNotifier notifier,
                CancellationToken ct) =>
            {
                await notifier.StreamToResponseAsync(user.GetUserId(), context.Response, ct);
                return Results.Empty;
            })
            .RequireAuthorization()
            .WithName(nameof(SubscribeEvents))
            .WithTags("Events")
            .WithSummary("Subscribe to SSE stream")
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}
