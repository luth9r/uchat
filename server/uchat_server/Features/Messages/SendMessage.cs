using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using uchat.Contracts;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Persistence;
using Wolverine;

namespace uchat_server.Features.Messages;

public static class SendMessage
{
    public sealed record Command(Guid ChatId, Guid SenderId, string Content, Guid? AttachmentId = null);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.ChatId).NotEmpty();
            RuleFor(x => x.SenderId).NotEmpty();
            RuleFor(x => x.Content)
                .NotEmpty()
                .MaximumLength(DomainConstraints.MessageMaxLength);
        }
    }

    public sealed class Endpoint : IEndpoint
    {
        public static void Map(IEndpointRouteBuilder app) =>
            app.MapPost(ApiRoutes.Chats.MessagesPattern, async (
                Guid chatId,
                SendMessageRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new Command(chatId, user.GetUserId(), request.Content, request.AttachmentId);
                var result = await bus.InvokeAsync<Result<SendMessageResponse>>(command, ct);

                return result.ToHttpResult(value =>
                    Results.Created(ApiRoutes.Messages.ById(value.MessageId), value));
            })
            .RequireAuthorization()
            .WithName(nameof(SendMessage))
            .WithTags("Messages")
            .WithSummary("Send message")
            .Produces<SendMessageResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}

public static class SendMessageHandler
{
    public static async Task<Result<SendMessageResponse>> Handle(
        SendMessage.Command command,
        AppDbContext db,
        IAttachmentStore attachmentStore,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (!await db.IsChatMemberAsync(command.ChatId, command.SenderId, cancellationToken))
        {
            return MessageErrors.NotChatMember;
        }

        if (command.AttachmentId.HasValue)
        {
            var attachmentExists = await db.Attachments.AnyAsync(
                a => a.Id == command.AttachmentId.Value && a.ChatId == command.ChatId,
                cancellationToken);

            if (!attachmentExists || !await attachmentStore.ExistsAsync(command.AttachmentId.Value, cancellationToken))
            {
                return MessageErrors.InvalidAttachment;
            }
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var messageResult = Message.Create(
            command.ChatId,
            command.SenderId,
            command.Content,
            utcNow,
            command.AttachmentId);
        if (messageResult.IsFailure)
        {
            return messageResult.Error;
        }

        var message = messageResult.Value;
        db.Messages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        return new SendMessageResponse(message.Id, message.SentAtUtc);
    }
}
