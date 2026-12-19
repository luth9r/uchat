using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Messages;

public static class ToggleReaction
{
    public sealed record Command(Guid MessageId, Guid ActorUserId, string Emoji);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.MessageId).NotEmpty();
            RuleFor(x => x.ActorUserId).NotEmpty();
            RuleFor(x => x.Emoji)
                .NotEmpty()
                .MaximumLength(DomainConstraints.ReactionEmojiMaxLength);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Messages.ReactionsPattern, async (
                Guid messageId,
                ToggleReactionRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(messageId, user.GetUserId(), request.Emoji);
                var result = await bus.InvokeAsync<Result<ToggleReactionResponse>>(command, ct);
                return result.ToHttpResult(Results.Ok);
            })
            .RequireAuthorization()
            .WithName(nameof(ToggleReaction))
            .WithTags("Messages")
            .WithSummary("Toggle reaction on a message")
            .Produces<ToggleReactionResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

public static class ToggleReactionHandler
{
    public static async Task<Result<ToggleReactionResponse>> Handle(
        ToggleReaction.Command command,
        AppDbContext db,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var message = await db.FindMessageByIdAsync(command.MessageId, cancellationToken);
        if (message is null)
        {
            return MessageErrors.NotFound;
        }

        if (!await db.IsChatMemberAsync(message.ChatId, command.ActorUserId, cancellationToken))
        {
            return MessageErrors.NotChatMember;
        }

        if (message.IsDeleted)
        {
            return MessageErrors.AlreadyDeleted;
        }

        var emoji = command.Emoji.Trim();
        var existing = await db.MessageReactions.FirstOrDefaultAsync(
            r => r.MessageId == message.Id && r.UserId == command.ActorUserId && r.Emoji == emoji,
            cancellationToken);

        if (existing is not null)
        {
            db.MessageReactions.Remove(existing);
        }
        else
        {
            var distinctEmojis = await db.MessageReactions
                .AsNoTracking()
                .Where(r => r.MessageId == message.Id)
                .Select(r => r.Emoji)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (!distinctEmojis.Contains(emoji, StringComparer.Ordinal) &&
                distinctEmojis.Count >= DomainConstraints.MaxDistinctReactionsPerMessage)
            {
                return Error.Validation("Message.MaxReactions", $"A message can have at most {DomainConstraints.MaxDistinctReactionsPerMessage} reactions.");
            }

            var reactionResult = MessageReaction.Create(
                message.Id,
                command.ActorUserId,
                emoji,
                timeProvider.GetUtcNow().UtcDateTime);
            if (reactionResult.IsFailure)
            {
                return reactionResult.Error;
            }

            db.MessageReactions.Add(reactionResult.Value);
        }

        message.RecordReactionUpdated();
        await db.SaveChangesAsync(cancellationToken);
        var rows = await db.MessageReactions
            .AsNoTracking()
            .Where(r => r.MessageId == message.Id)
            .ToListAsync(cancellationToken);

        var summary = rows
            .GroupBy(r => r.Emoji)
            .Select(g => new MessageReactionDto(
                g.Key,
                g.Count(),
                g.Any(r => r.UserId == command.ActorUserId)))
            .OrderByDescending(r => r.Count)
            .ThenBy(r => r.Emoji, StringComparer.Ordinal)
            .ToList();

        return new ToggleReactionResponse(message.Id, summary);
    }
}
