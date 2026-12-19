using System.Security.Claims;

namespace uchat_server.Infrastructure.Http;

internal static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var userId)
            ? userId
            : throw new UnauthorizedAccessException("Authenticated principal is missing a valid UserId claim.");
    }
}
