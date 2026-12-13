using NSubstitute;
using Shouldly;
using uchat_server.Domain.Users;
using uchat_server.Features.Auth;
using uchat_server.Infrastructure.Networking;

namespace uchat_server.Tests.Features;

public sealed class LogoutUserTests
{
    [Fact]
    public async Task Handle_RevokesSessionAndDisconnectsUser()
    {
        var userId = Guid.NewGuid();
        var sessionStore = Substitute.For<ISessionStore>();
        var notifier = Substitute.For<IPushNotifier>();

        var result = await LogoutUserHandler.Handle(
            new LogoutUser.Command(userId),
            sessionStore,
            notifier,
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        sessionStore.Received(1).RevokeSession(userId);
        await notifier.Received(1).DisconnectUserAsync(userId, Arg.Any<CancellationToken>());
    }
}
