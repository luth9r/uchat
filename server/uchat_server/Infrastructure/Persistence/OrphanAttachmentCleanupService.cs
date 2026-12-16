using uchat_server.Domain.Attachments;

namespace uchat_server.Infrastructure.Persistence;

public sealed partial class OrphanAttachmentCleanupService : BackgroundService
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan DefaultGracePeriod = TimeSpan.FromHours(1);

    private readonly ILogger<OrphanAttachmentCleanupService> _logger;

    public OrphanAttachmentCleanupService(
        IServiceScopeFactory scopeFactory,
        IAttachmentStore attachmentStore,
        TimeProvider timeProvider,
        ILogger<OrphanAttachmentCleanupService> logger)
    {
        _logger = logger;
    }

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
                LogCleanupFailed(_logger, ex);
            }
        }
    }

    public Task<int> CleanupOnceAsync(TimeSpan gracePeriod, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
