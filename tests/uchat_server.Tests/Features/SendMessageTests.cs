using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Messages;
using uchat_server.Features.Messages;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class SendMessageTests : SqliteTestBase
{
    private readonly IAttachmentStore _attachmentStore = Substitute.For<IAttachmentStore>();

    [Fact]
    public async Task Handle_WhenSenderIsMember_PersistsMessageWithSentAtAndDomainEvent()
    {
        var senderId = Guid.NewGuid();
        var chat = await SeedChatAsync(senderId, Guid.NewGuid());
        var content = TestFakers.MessageContent();

        var result = await SendMessageHandler.Handle(
            new SendMessage.Command(chat.Id, senderId, content),
            Db,
            _attachmentStore,
            TimeProvider,
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.MessageId.ShouldNotBe(Guid.Empty);
        result.Value.SentAtUtc.ShouldBe(FixedUtcNow);

        var saved = await Db.Messages.FindAsync(result.Value.MessageId);
        saved.ShouldNotBeNull();
        saved.Content.ShouldBe(content);
        saved.SentAtUtc.ShouldBe(FixedUtcNow);
        saved.DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<MessageSentDomainEvent>();
    }

    [Fact]
    public async Task Handle_WhenSenderIsNotMember_ReturnsForbiddenWithoutSaving()
    {
        var chat = await SeedChatAsync();

        var result = await SendMessageHandler.Handle(
            new SendMessage.Command(chat.Id, Guid.NewGuid(), TestFakers.MessageContent()),
            Db,
            _attachmentStore,
            TimeProvider,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.NotChatMember);
        (await Db.Messages.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyContent_ReturnsValidationError()
    {
        var validator = new SendMessage.Validator();
        var result = validator.Validate(new SendMessage.Command(Guid.NewGuid(), Guid.NewGuid(), "   "));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SendMessage.Command.Content));
    }
}
