using Shouldly;
using uchat_server.Domain.Chats;

namespace uchat_server.Tests.Domain;

public sealed class ChatTests
{
    [Fact]
    public void Create_WithDistinctUsers_AddsBothMembers()
    {
        var firstUserId = Guid.NewGuid();
        var secondUserId = Guid.NewGuid();

        var result = Chat.Create(firstUserId, secondUserId);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Members.Count.ShouldBe(2);
        result.Value.HasMember(firstUserId).ShouldBeTrue();
        result.Value.HasMember(secondUserId).ShouldBeTrue();
        result.Value.HasMember(Guid.NewGuid()).ShouldBeFalse();
    }

    [Fact]
    public void Create_WithEmptyParticipant_ReturnsEmptyParticipantError()
    {
        var firstEmpty = Chat.Create(Guid.Empty, Guid.NewGuid());
        var secondEmpty = Chat.Create(Guid.NewGuid(), Guid.Empty);

        firstEmpty.IsFailure.ShouldBeTrue();
        firstEmpty.Error.ShouldBe(ChatErrors.EmptyParticipant);

        secondEmpty.IsFailure.ShouldBeTrue();
        secondEmpty.Error.ShouldBe(ChatErrors.EmptyParticipant);
    }

    [Fact]
    public void Create_WithSameUser_ReturnsSameUserError()
    {
        var userId = Guid.NewGuid();

        var result = Chat.Create(userId, userId);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(ChatErrors.SameUser);
    }
}
