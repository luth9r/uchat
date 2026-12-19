using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Shouldly;
using uchat.Contracts;
using uchat_server.Domain.Invites;
using uchat_server.Features.Invites;
using uchat_server.Infrastructure.Persistence;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class CreateInviteTests : SqliteTestBase
{
    [Fact]
    public async Task Handle_RegistrationInvites_EnforcesDailyLimitOfThreeAndResetsNextDay()
    {
        var issuer = TestFakers.CreateUser();
        Db.Users.Add(issuer);
        await Db.SaveChangesAsync();

        var day1 = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        TimeProvider.GetUtcNow().Returns(day1);

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var inviteStore = new MemoryCacheInviteStore(memoryCache);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Invites:DailyRegistrationLimit"] = "3",
            })
            .Build();

        for (var i = 0; i < 3; i++)
        {
            var ok = await CreateInviteHandler.Handle(
                new CreateInvite.Command(issuer.Id, InviteType.Registration),
                Db,
                inviteStore,
                config,
                TimeProvider,
                CancellationToken.None);
            ok.IsSuccess.ShouldBeTrue($"Registration invite #{i + 1} should succeed.");
            ok.Value.RemainingToday.ShouldBe(2 - i);
        }

        var fourth = await CreateInviteHandler.Handle(
            new CreateInvite.Command(issuer.Id, InviteType.Registration),
            Db,
            inviteStore,
            config,
            TimeProvider,
            CancellationToken.None);
        fourth.IsFailure.ShouldBeTrue();
        fourth.Error.ShouldBe(InviteErrors.DailyLimitReached);

        // DirectChat invites remain allowed even after hitting the daily registration limit.
        var directChatInvite = await CreateInviteHandler.Handle(
            new CreateInvite.Command(issuer.Id, InviteType.DirectChat),
            Db,
            inviteStore,
            config,
            TimeProvider,
            CancellationToken.None);
        directChatInvite.IsSuccess.ShouldBeTrue();

        // Next UTC day resets the registration quota.
        TimeProvider.GetUtcNow().Returns(day1.AddDays(1));
        var nextDayInvite = await CreateInviteHandler.Handle(
            new CreateInvite.Command(issuer.Id, InviteType.Registration),
            Db,
            inviteStore,
            config,
            TimeProvider,
            CancellationToken.None);
        nextDayInvite.IsSuccess.ShouldBeTrue();
    }
}
