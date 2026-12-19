using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using uchat_server.Domain.Users;

namespace uchat_server.Infrastructure.Security;

public sealed class MemoryCacheSessionStore(IMemoryCache cache) : ISessionStore
{
    private static readonly TimeSpan SessionSlidingTtl = TimeSpan.FromMinutes(15);
    private readonly Lock _gate = new();

    public string IssueSession(Guid userId)
    {
        var newToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var options = new MemoryCacheEntryOptions
        {
            SlidingExpiration = SessionSlidingTtl,
        };

        lock (_gate)
        {
            if (cache.TryGetValue<string>(UserKey(userId), out var previousToken) &&
                !string.IsNullOrEmpty(previousToken))
            {
                cache.Remove(TokenKey(previousToken));
            }

            cache.Set(UserKey(userId), newToken, options);
            cache.Set(TokenKey(newToken), userId, options);
            return newToken;
        }
    }

    public bool TryGetUserId(string token, out Guid userId)
    {
        userId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        lock (_gate)
        {
            if (cache.TryGetValue(TokenKey(token.Trim()), out userId) && userId != Guid.Empty)
            {
                cache.TryGetValue(UserKey(userId), out _);
                return true;
            }

            return false;
        }
    }

    public string? GetActiveToken(Guid userId)
    {
        lock (_gate)
        {
            return cache.TryGetValue<string>(UserKey(userId), out var token) && !string.IsNullOrEmpty(token)
                ? token
                : null;
        }
    }

    public void Touch(Guid userId)
    {
        lock (_gate)
        {
            if (cache.TryGetValue(UserKey(userId), out string? token) && token is { Length: > 0 })
            {
                cache.TryGetValue(TokenKey(token), out _);
            }
        }
    }

    public void RevokeSession(Guid userId)
    {
        lock (_gate)
        {
            if (cache.TryGetValue(UserKey(userId), out string? previousToken) &&
                previousToken is { Length: > 0 })
            {
                cache.Remove(TokenKey(previousToken));
            }

            cache.Remove(UserKey(userId));
        }
    }

    public void RevokeIfMatching(Guid userId, string expectedToken)
    {
        lock (_gate)
        {
            if (cache.TryGetValue(UserKey(userId), out string? currentToken) &&
                string.Equals(currentToken, expectedToken, StringComparison.Ordinal))
            {
                cache.Remove(TokenKey(currentToken!));
                cache.Remove(UserKey(userId));
            }
        }
    }

    private static string UserKey(Guid userId) => $"session:user:{userId}";
    private static string TokenKey(string token) => $"session:token:{token}";
}
