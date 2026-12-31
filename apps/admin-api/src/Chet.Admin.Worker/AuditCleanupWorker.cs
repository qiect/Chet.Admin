using Chet.Admin.Application.Modules.Audit.Contracts;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Worker;

/// <summary>
/// 周期清理超过保留天数的审计日志。
/// </summary>
public sealed class AuditCleanupWorker : BackgroundService
{
    /// <summary>
    /// 作用域工厂，用于每次清理时创建独立作用域以解析依赖作用域的审计日志服务。
    /// </summary>
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>
    /// 清理任务配置，包含启用开关、执行间隔与保留天数。
    /// </summary>
    private readonly AuditCleanupOptions _options;

    /// <summary>
    /// 日志记录器，用于记录清理结果与异常信息。
    /// </summary>
    private readonly ILogger<AuditCleanupWorker> _logger;

    /// <summary>
    /// 初始化审计日志清理后台任务的新实例。
    /// </summary>
    /// <param name="scopeFactory">用于创建依赖注入作用域的工厂</param>
    /// <param name="options">清理任务配置的选项包装器</param>
    /// <param name="logger">日志记录器</param>
    public AuditCleanupWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<AuditCleanupOptions> options,
        ILogger<AuditCleanupWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// 按配置的间隔周期执行审计日志清理。
    /// </summary>
    /// <remarks>
    /// 若配置中禁用了任务则记录日志后直接返回。任务启动后立即执行一次清理，此后每次周期计时到达时重复执行；
    /// 单次清理中的异常会被捕获并记录，不会终止后台任务，仅在停止令牌触发时结束循环。
    /// </remarks>
    /// <param name="stoppingToken">应用程序停止时触发的中止令牌</param>
    /// <returns>表示后台清理循环的任务</returns>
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
