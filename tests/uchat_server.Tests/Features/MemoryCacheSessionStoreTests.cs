using Microsoft.Extensions.Caching.Memory;
using Shouldly;
using uchat_server.Infrastructure.Security;

namespace uchat_server.Tests.Features;

public sealed class MemoryCacheSessionStoreTests
{
    [Fact]
    public void RevokeIfMatching_OnlyRevokesWhenTokenMatches()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var store = new MemoryCacheSessionStore(cache);
        var userId = Guid.NewGuid();

        var firstToken = store.IssueSession(userId);
        var secondToken = store.IssueSession(userId);

        store.RevokeIfMatching(userId, firstToken);
        store.TryGetUserId(secondToken, out var resolvedId).ShouldBeTrue();
        resolvedId.ShouldBe(userId);

        store.RevokeIfMatching(userId, secondToken);
        store.TryGetUserId(secondToken, out _).ShouldBeFalse();
        store.GetActiveToken(userId).ShouldBeNull();
    }

    [Fact]
    public void Touch_RefreshesActiveSessionWithoutChangingToken()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var store = new MemoryCacheSessionStore(cache);
        var userId = Guid.NewGuid();

        var token = store.IssueSession(userId);
        store.Touch(userId);

        store.GetActiveToken(userId).ShouldBe(token);
        store.TryGetUserId(token, out var resolvedId).ShouldBeTrue();
        resolvedId.ShouldBe(userId);
    }
}
