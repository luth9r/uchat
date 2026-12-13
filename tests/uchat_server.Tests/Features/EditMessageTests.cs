using Shouldly;
using uchat_server.Domain.Messages;
using uchat_server.Features.Messages;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class EditMessageTests : SqliteTestBase
{
    [Fact]
    public async Task Handle_ByAuthor_UpdatesContentAndMarksIsEdited()
    {
        var senderId = Guid.NewGuid();
        var message = await SeedMessageAsync(senderId: senderId);
        var updatedContent = TestFakers.MessageContent();

        var result = await EditMessageHandler.Handle(
            new EditMessage.Command(message.Id, senderId, updatedContent),
            Db,
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var reloaded = await Db.Messages.FindAsync(message.Id);
        reloaded.ShouldNotBeNull();
        reloaded.Content.ShouldBe(updatedContent);
        reloaded.IsEdited.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenMessageNotFound_ReturnsNotFoundError()
    {
        var result = await EditMessageHandler.Handle(
            new EditMessage.Command(Guid.NewGuid(), Guid.NewGuid(), TestFakers.MessageContent()),
            Db,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.NotFound);
    }

    [Fact]
    public async Task Handle_ByNonAuthor_ReturnsNotAuthorError()
    {
        var message = await SeedMessageAsync();

        var result = await EditMessageHandler.Handle(
            new EditMessage.Command(message.Id, Guid.NewGuid(), TestFakers.MessageContent()),
            Db,
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(MessageErrors.NotAuthor);
    }

    [Fact]
    public void Validate_WithEmptyNewContent_ReturnsValidationError()
    {
        var validator = new EditMessage.Validator();
        var result = validator.Validate(new EditMessage.Command(Guid.NewGuid(), Guid.NewGuid(), ""));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(EditMessage.Command.NewContent));
    }
}
