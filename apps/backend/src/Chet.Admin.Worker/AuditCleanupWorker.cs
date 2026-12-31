using Chet.Admin.Application.Modules.Audit.Contracts;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Worker;

/// <summary>
/// 周期清理超过保留天数的审计日志。
/// </summary>
public sealed class AuditCleanupWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AuditCleanupOptions _options;
    private readonly ILogger<AuditCleanupWorker> _logger;

    public AuditCleanupWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<AuditCleanupOptions> options,
        ILogger<AuditCleanupWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Audit cleanup is disabled.");
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.IntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var auditLogService = scope.ServiceProvider.GetRequiredService<IAuditLogService>();
                var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, _options.RetentionDays));
                await auditLogService.ClearBeforeAsync(cutoff);
                _logger.LogInformation("Audit logs before {Cutoff:o} cleaned.", cutoff);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Audit cleanup failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
