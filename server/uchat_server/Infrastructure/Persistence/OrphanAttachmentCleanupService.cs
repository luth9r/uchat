using Microsoft.EntityFrameworkCore;
using uchat_server.Domain.Attachments;

namespace uchat_server.Infrastructure.Persistence;

public sealed partial class OrphanAttachmentCleanupService(
    IServiceScopeFactory scopeFactory,
    IAttachmentStore attachmentStore,
    TimeProvider timeProvider,
    ILogger<OrphanAttachmentCleanupService> logger) : BackgroundService
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan DefaultGracePeriod = TimeSpan.FromHours(1);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to clean up orphaned attachments.")]
    private static partial void LogCleanupFailed(ILogger logger, Exception exception);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(DefaultInterval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await CleanupOnceAsync(DefaultGracePeriod, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogCleanupFailed(logger, ex);
            }
        }
    }

    public async Task<int> CleanupOnceAsync(TimeSpan gracePeriod, CancellationToken cancellationToken = default)
    {
        var cutoffUtc = timeProvider.GetUtcNow().UtcDateTime - gracePeriod;

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var orphans = await db.Attachments
            .Where(a => a.CreatedAtUtc <= cutoffUtc && !db.Messages.Any(m => m.AttachmentId == a.Id))
            .ToListAsync(cancellationToken);

        if (orphans.Count == 0)
        {
            return 0;
        }

        foreach (var orphan in orphans)
        {
            await attachmentStore.DeleteAsync(orphan.Id, cancellationToken);
        }

        db.Attachments.RemoveRange(orphans);
        await db.SaveChangesAsync(cancellationToken);
        return orphans.Count;
    }
}
