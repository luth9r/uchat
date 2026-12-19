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
    public static async Task<Result<IReadOnlyList<ChatDto>>> Handle(
        GetChats.Query query,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var chats = await (
            from own in db.ChatMembers.AsNoTracking()
            where own.UserId == query.UserId
            join chat in db.Chats.AsNoTracking() on own.ChatId equals chat.Id
            join peer in db.ChatMembers.AsNoTracking() on own.ChatId equals peer.ChatId
            where peer.UserId != query.UserId
            join peerUser in db.Users.AsNoTracking() on peer.UserId equals peerUser.Id
            let lastMessageAtUtc = db.Messages
                .Where(m => m.ChatId == own.ChatId)
                .Max(m => (DateTime?)m.SentAtUtc)
            orderby lastMessageAtUtc descending, own.ChatId descending
            select new ChatDto(
                own.ChatId,
                peer.UserId,
                peerUser.PublicKey,
                lastMessageAtUtc,
                chat.KeyExchangeInitiatorUserId,
                chat.KeyExchangePayload))
            .ToListAsync(cancellationToken);

        return chats;
    }
}
