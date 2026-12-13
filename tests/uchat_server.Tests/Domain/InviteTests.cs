using Shouldly;
using uchat.Contracts;
using uchat_server.Domain.Invites;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Domain;

public sealed class InviteTests
{
    private static readonly DateTime Now = TestFakers.DefaultUtcNow;

    [Fact]
    public void Create_WithoutExplicitCode_GeneratesValidCode()
    {
        var result = Invite.Create(
            InviteType.Registration,
            issuerUserId: null,
            Now.AddHours(1),
            Now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Code.ShouldNotBeNullOrWhiteSpace();
        result.Value.Code.Length.ShouldBe(16);
    }

    [Fact]
    public void Create_DirectChatWithoutIssuer_ReturnsMissingIssuerError()
    {
        var result = Invite.Create(
            TestFakers.InviteCode(),
            InviteType.DirectChat,
            issuerUserId: null,
            Now.AddHours(1),
            Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(InviteErrors.MissingIssuer);
    }

    [Fact]
    public void Create_WithPastExpiration_ReturnsInvalidExpirationError()
    {
        var result = Invite.Create(
            TestFakers.InviteCode(),
            InviteType.Registration,
            issuerUserId: null,
            Now,
            Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(InviteErrors.InvalidExpiration);
    }

    [Fact]
    public void Consume_ValidInvite_MarksConsumedAndPreventsReuse()
    {
        var invite = TestFakers.CreateInvite(type: InviteType.Registration);
        var consumerId = Guid.NewGuid();

        var firstConsume = invite.Consume(consumerId, Now.AddMinutes(5));
        var secondConsume = invite.Consume(Guid.NewGuid(), Now.AddMinutes(6));

        firstConsume.IsSuccess.ShouldBeTrue();
        invite.IsConsumed.ShouldBeTrue();
        invite.ConsumedByUserId.ShouldBe(consumerId);

        secondConsume.IsFailure.ShouldBeTrue();
        secondConsume.Error.ShouldBe(InviteErrors.AlreadyUsed);
    }

    [Fact]
    public void Consume_ExpiredInvite_ReturnsExpiredError()
    {
        var expiresAt = Now.AddHours(1);
        var invite = TestFakers.CreateInvite(expiresAtUtc: expiresAt);

        var result = invite.Consume(Guid.NewGuid(), expiresAt);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(InviteErrors.Expired);
    }

    [Fact]
    public void Consume_DirectChatByIssuer_ReturnsCannotAcceptOwnInviteError()
    {
        var issuerId = Guid.NewGuid();
        var invite = TestFakers.CreateInvite(type: InviteType.DirectChat, issuerUserId: issuerId);

        var result = invite.Consume(issuerId, Now.AddMinutes(5));

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(InviteErrors.CannotAcceptOwnInvite);
    }
}
