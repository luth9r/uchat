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
    public static Task<Result<GetChatMessagesResponse>> Handle(
        GetChatMessages.Query query,
        AppDbContext db,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
