using Microsoft.EntityFrameworkCore;
using uchat_server.Domain.Messages;
using uchat_server.Domain.Users;

namespace uchat_server.Infrastructure.Persistence;

public static class AppDbContextExtensions
{
    public static Task<bool> IsChatMemberAsync(
        this AppDbContext db,
        Guid chatId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.ChatMembers.AnyAsync(
            member => member.ChatId == chatId && member.UserId == userId,
            cancellationToken);

    public static Task<bool> DirectChatExistsAsync(
        this AppDbContext db,
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken = default) =>
        db.Chats.AnyAsync(
            chat => chat.Members.Any(m => m.UserId == firstUserId) &&
                    chat.Members.Any(m => m.UserId == secondUserId),
            cancellationToken);

    public static Task<Message?> FindMessageByIdAsync(
        this AppDbContext db,
        Guid messageId,
        CancellationToken cancellationToken = default) =>
        db.Messages.FirstOrDefaultAsync(
            message => message.Id == messageId,
            cancellationToken);

    public static Task<User?> FindUserByIdAsync(
        this AppDbContext db,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.Users.FirstOrDefaultAsync(
            user => user.Id == userId,
            cancellationToken);
}
