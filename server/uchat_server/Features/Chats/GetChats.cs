using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Chats;

public static class GetChats
{
    public sealed record Query(Guid UserId);

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.UserId).NotEmpty();
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapGet(ApiRoutes.Chats.List, async (
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result<IReadOnlyList<ChatDto>>>(
                    new Query(user.GetUserId()),
                    ct);
                return result.ToHttpResult(Results.Ok);
            })
            .RequireAuthorization()
            .WithName(nameof(GetChats))
            .WithTags("Chats")
            .WithSummary("Get user chats")
            .Produces<IReadOnlyList<ChatDto>>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}

public static class GetChatsHandler
{
    public static Task<Result<IReadOnlyList<ChatDto>>> Handle(
        GetChats.Query query,
        AppDbContext db,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
