using TunasRidean.ServiceQueue.Host.Services;

namespace TunasRidean.ServiceQueue.Host.Jobs;

/// <summary>
/// Periodic .NET Background Service running:
/// - IdmsRetrySyncJob every 15 seconds (E7 resilience)
/// - ClosingTimeNoShowJob every 60 seconds after Branch.ClosingTime (default 17:00 WIB - E5)
/// - DailyQueueResetJob on date rollover at 00:00 WIB (E9)
/// </summary>
public class QueueMaintenanceHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<QueueMaintenanceHostedService> _logger;
    private DateTime _lastClosingCheckMinute = DateTime.MinValue;
    private DateTime _lastDailyResetDate = DateTime.MinValue;

    public QueueMaintenanceHostedService(IServiceScopeFactory scopeFactory, ILogger<QueueMaintenanceHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var manager = scope.ServiceProvider.GetRequiredService<ServiceQueueManager>();
                var localNow = manager.LocalNow();

                // 1. E7: Auto-retry pending IDMS syncs every tick
                var synced = await manager.RunIdmsRetrySyncJobAsync(stoppingToken);
                if (synced > 0)
                    _logger.LogInformation("[IdmsRetrySyncJob] Synced {Count} pending queues to IDMS.", synced);

                // 2. E5: Closing time No-Show check once per minute
                if ((localNow - _lastClosingCheckMinute).TotalSeconds >= 55)
                {
                    _lastClosingCheckMinute = localNow;
                    var noShows = await manager.RunClosingTimeNoShowJobAsync(false, localNow, stoppingToken);
                    if (noShows > 0)
                        _logger.LogInformation("[ClosingTimeNoShowJob] Marked {Count} unattended queues as NoShow.", noShows);
                }

                // 3. E9: Daily reset check at 00:00 rollover
                if (_lastDailyResetDate.Date < localNow.Date)
                {
                    var cancelled = await manager.RunDailyResetJobAsync(false, localNow, stoppingToken);
                    _lastDailyResetDate = localNow.Date;
                    if (cancelled > 0)
                        _logger.LogInformation("[DailyQueueResetJob] Closed {Count} unserved queues from prior date as Cancelled.", cancelled);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "QueueMaintenanceHostedService tick error.");
            }

            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }
}
