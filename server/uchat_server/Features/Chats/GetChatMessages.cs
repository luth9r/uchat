using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Chats;

public static class GetChatMessages
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 100;

    public sealed record Query(
        Guid ChatId,
        Guid UserId,
        Guid? BeforeId = null,
        int Limit = DefaultLimit);

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.ChatId).NotEmpty();
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.Limit).InclusiveBetween(1, MaxLimit);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapGet(ApiRoutes.Chats.MessagesPattern, async (
                Guid chatId,
                Guid? beforeId,
                int? limit,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result<GetChatMessagesResponse>>(
                    new Query(chatId, user.GetUserId(), beforeId, limit ?? DefaultLimit),
                    ct);
                return result.ToHttpResult(Results.Ok);
            })
            .RequireAuthorization()
            .WithName(nameof(GetChatMessages))
            .WithTags("Chats")
            .WithSummary("Get chat messages")
            .Produces<GetChatMessagesResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}

public static class GetChatMessagesHandler
{
    public static async Task<Result<GetChatMessagesResponse>> Handle(
        GetChatMessages.Query query,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        if (!await db.IsChatMemberAsync(query.ChatId, query.UserId, cancellationToken))
        {
            return MessageErrors.NotChatMember;
        }

        var messagesQuery = db.Messages
            .AsNoTracking()
            .Where(m => m.ChatId == query.ChatId);

        if (query.BeforeId.HasValue)
        {
            var beforeId = query.BeforeId.Value;
            messagesQuery = messagesQuery.Where(m => m.Id.CompareTo(beforeId) < 0);
        }

        var page = await messagesQuery
            .OrderByDescending(m => m.Id)
            .Take(query.Limit + 1)
            .Select(m => new MessageDto(
                m.Id,
                m.SenderId,
                m.Content,
                m.SentAtUtc,
                m.IsEdited,
                m.IsDeleted,
                m.AttachmentId,
                null))
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > query.Limit;
        if (hasMore)
        {
            page.RemoveAt(page.Count - 1);
        }

        page.Reverse();
        if (page.Count > 0)
        {
            var messageIds = page.Select(m => m.MessageId).ToList();
            var reactions = await db.MessageReactions
                .AsNoTracking()
                .Where(r => messageIds.Contains(r.MessageId))
                .ToListAsync(cancellationToken);

            if (reactions.Count > 0)
            {
                var grouped = reactions
                    .GroupBy(r => r.MessageId)
                    .ToDictionary(
                        g => g.Key,
                        g => (IReadOnlyList<MessageReactionDto>)g
                            .GroupBy(r => r.Emoji)
                            .Select(eg => new MessageReactionDto(
                                eg.Key,
                                eg.Count(),
                                eg.Any(r => r.UserId == query.UserId)))
                            .OrderByDescending(r => r.Count)
                            .ThenBy(r => r.Emoji, StringComparer.Ordinal)
                            .ToList());

                for (var i = 0; i < page.Count; i++)
                {
                    if (grouped.TryGetValue(page[i].MessageId, out var msgReactions))
                    {
                        page[i] = page[i] with { Reactions = msgReactions };
                    }
                }
            }
        }

        Guid? nextBeforeId = hasMore ? page[0].MessageId : null;

        return new GetChatMessagesResponse(page, nextBeforeId, hasMore);
    }
}
