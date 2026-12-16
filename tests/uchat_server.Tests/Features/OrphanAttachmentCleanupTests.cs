using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Messages;
using uchat_server.Infrastructure.Persistence;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Features;

public sealed class OrphanAttachmentCleanupTests : SqliteTestBase
{
    [Fact]
    public async Task CleanupOnceAsync_DeletesOnlyExpiredUnreferencedAttachments()
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        TimeProvider.GetUtcNow().Returns(new DateTimeOffset(now));

        var userId = Guid.NewGuid();
        var chat = TestFakers.CreateChat(userId, Guid.NewGuid());
        Db.Chats.Add(chat);

        var referencedOld = Attachment.Create(chat.Id, userId, 10, "application/octet-stream", now.AddHours(-3)).Value;
        var orphanOld = Attachment.Create(chat.Id, userId, 10, "application/octet-stream", now.AddHours(-2)).Value;
        var orphanRecent = Attachment.Create(chat.Id, userId, 10, "application/octet-stream", now.AddMinutes(-10)).Value;
        Db.Attachments.AddRange(referencedOld, orphanOld, orphanRecent);

        var msg = Message.Create(chat.Id, userId, "with-file", now.AddHours(-3), referencedOld.Id).Value;
        Db.Messages.Add(msg);
        await Db.SaveChangesAsync();

        var attachmentStore = Substitute.For<IAttachmentStore>();
        var scope = Substitute.For<IServiceScope>();
        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(AppDbContext)).Returns(Db);
        scope.ServiceProvider.Returns(serviceProvider);

        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        scopeFactory.CreateAsyncScope().Returns(new AsyncServiceScope(scope));

        var service = new OrphanAttachmentCleanupService(
            scopeFactory,
            attachmentStore,
            TimeProvider,
            NullLogger<OrphanAttachmentCleanupService>.Instance);

        var removed = await service.CleanupOnceAsync(TimeSpan.FromHours(1));

        removed.ShouldBe(1);
        await attachmentStore.Received(1).DeleteAsync(orphanOld.Id, Arg.Any<CancellationToken>());
        await attachmentStore.DidNotReceive().DeleteAsync(referencedOld.Id, Arg.Any<CancellationToken>());
        await attachmentStore.DidNotReceive().DeleteAsync(orphanRecent.Id, Arg.Any<CancellationToken>());

        var remainingIds = await Db.Attachments.Select(a => a.Id).ToListAsync();
        remainingIds.ShouldContain(referencedOld.Id);
        remainingIds.ShouldContain(orphanRecent.Id);
        remainingIds.ShouldNotContain(orphanOld.Id);
    }
}
