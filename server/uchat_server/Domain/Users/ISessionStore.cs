namespace uchat_server.Domain.Users;

public interface ISessionStore
{
    string IssueSession(Guid userId);
    bool TryGetUserId(string token, out Guid userId);
    string? GetActiveToken(Guid userId);
    void Touch(Guid userId);
    void RevokeSession(Guid userId);
    void RevokeIfMatching(Guid userId, string expectedToken);
}
