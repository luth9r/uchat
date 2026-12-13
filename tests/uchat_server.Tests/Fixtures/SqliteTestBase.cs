using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using uchat_server.Domain.Chats;
using uchat_server.Domain.Messages;
using uchat_server.Infrastructure.Persistence;

namespace uchat_server.Tests.Fixtures;

public abstract class SqliteTestBase : IAsyncLifetime, IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected static DateTime FixedUtcNow => TestFakers.DefaultUtcNow;
    protected TimeProvider TimeProvider { get; } = Substitute.For<TimeProvider>();
    protected AppDbContext Db { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        TimeProvider.GetUtcNow().Returns(new DateTimeOffset(FixedUtcNow));

        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        Db = new AppDbContext(options);
        await Db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await Db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    public void Dispose()
    {
        Db?.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    protected async Task<Chat> SeedChatAsync(Guid? firstUserId = null, Guid? secondUserId = null)
    {
        var chat = TestFakers.CreateChat(firstUserId, secondUserId);
        Db.Chats.Add(chat);
        await Db.SaveChangesAsync();
        return chat;
    }

    protected async Task<Message> SeedMessageAsync(
        Guid? chatId = null,
        Guid? senderId = null,
        string? content = null)
    {
        var authorId = senderId ?? Guid.NewGuid();
        var targetChatId = chatId ?? (await SeedChatAsync(authorId, Guid.NewGuid())).Id;

        var message = TestFakers.CreateMessage(targetChatId, authorId, content, FixedUtcNow);
        Db.Messages.Add(message);
        await Db.SaveChangesAsync();
        message.ClearDomainEvents();
        return message;
    }
}
