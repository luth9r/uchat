using NSubstitute;
using Shouldly;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Messages;
using uchat_server.Features.Messages;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class DeleteMessageTests : SqliteTestBase
{
    private readonly IAttachmentStore _attachmentStore = Substitute.For<IAttachmentStore>();

    [Fact]
    public async Task Handle_ByAuthor_MarksDeletedAndClearsContent()
    {
        var senderId = Guid.NewGuid();
        var message = await SeedMessageAsync(senderId: senderId);

        var result = await DeleteMessageHandler.Handle(
            new DeleteMessage.Command(message.Id, senderId),
            Db,
            _attachmentStore,
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var reloaded = await Db.Messages.FindAsync(message.Id);
        reloaded.ShouldNotBeNull();
        reloaded.IsDeleted.ShouldBeTrue();
        reloaded.Content.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_WhenMessageNotFound_ReturnsNotFoundError()
    {
        var result = await DeleteMessageHandler.Handle(
            new DeleteMessage.Command(Guid.NewGuid(), Guid.NewGuid()),
            Db,
            _attachmentStore,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.NotFound);
    }

    [Fact]
    public async Task Handle_ByNonAuthor_ReturnsNotAuthorError()
    {
        var message = await SeedMessageAsync();

        var result = await DeleteMessageHandler.Handle(
            new DeleteMessage.Command(message.Id, Guid.NewGuid()),
            Db,
            _attachmentStore,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.NotAuthor);
    }

    [Fact]
    public void Validate_WithEmptyIds_ReturnsValidationErrors()
    {
        var validator = new DeleteMessage.Validator();
        var result = validator.Validate(new DeleteMessage.Command(Guid.Empty, Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.Count.ShouldBe(2);
    }
}
