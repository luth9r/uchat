namespace uchat_server.Domain.Users;

public interface IPasswordHasher
{
    string Hash(string clientAuthHash);
    bool Verify(string clientAuthHash, string storedPasswordHash);
}
