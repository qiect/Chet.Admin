namespace Chet.Admin.Worker;

/// <summary>
/// 审计日志清理任务配置项。
/// </summary>
public sealed class AuditCleanupOptions
{
    /// <summary>
    /// 是否启用周期性清理；为 false 时后台任务直接退出。
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 清理执行间隔（分钟），默认 60；运行时若小于 1 则按 1 分钟处理。
    /// </summary>
    public int IntervalMinutes { get; set; } = 60;

    /// <summary>
    /// 日志保留天数，默认 90；早于“当前 UTC 时间减去保留天数”的日志会被清理，小于 1 时按 1 天处理。
    /// </summary>
    public int RetentionDays { get; set; } = 90;
}
