namespace Chet.Admin.Worker;

public sealed class AuditCleanupOptions
{
    public bool Enabled { get; set; } = true;
    public int IntervalMinutes { get; set; } = 60;
    public int RetentionDays { get; set; } = 90;
}
