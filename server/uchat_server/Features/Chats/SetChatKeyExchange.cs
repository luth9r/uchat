using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Chats;
using uchat_server.Domain.Common;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Networking;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Chats;

public static class SetChatKeyExchange
{
    public sealed record Command(Guid ChatId, Guid ActorUserId, string KeyExchangePayload);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.ChatId).NotEmpty();
            RuleFor(x => x.ActorUserId).NotEmpty();
            RuleFor(x => x.KeyExchangePayload)
                .NotEmpty()
                .MaximumLength(DomainConstraints.KeyExchangePayloadMaxLength);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPut(ApiRoutes.Chats.KeyExchangePattern, async (
                Guid chatId,
                SetChatKeyExchangeRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(chatId, user.GetUserId(), request.KeyExchangePayload);
                var result = await bus.InvokeAsync<Result>(command, ct);
                return result.ToHttpResult();
            })
            .RequireAuthorization()
            .WithName(nameof(SetChatKeyExchange))
            .WithTags("Chats")
            .WithSummary("Establish hybrid post-quantum key exchange payload for a chat")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

public static class SetChatKeyExchangeHandler
{
    public static async Task<Result> Handle(
        SetChatKeyExchange.Command command,
        AppDbContext db,
        IPushNotifier notifier,
        CancellationToken cancellationToken)
    {
        var chat = await db.Chats
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == command.ChatId, cancellationToken);

        if (chat is null)
        {
            return ChatErrors.NotFound;
        }

        var result = chat.SetKeyExchange(command.ActorUserId, command.KeyExchangePayload);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await db.SaveChangesAsync(cancellationToken);

        await notifier.NotifyChatAsync(
            chat.Id,
            ChatEventTypes.ChatKeyUpdated,
            new
            {
                ChatId = chat.Id,
                InitiatorUserId = command.ActorUserId,
                KeyExchangePayload = chat.KeyExchangePayload,
            },
            cancellationToken);

        return Result.Success();
    }
}
