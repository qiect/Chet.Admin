namespace Chet.Admin.Application.Modules.SystemSettings.Dtos.Notification;

/// <summary>
/// 通知 DTO。
/// </summary>
public class NotificationDto
{
    /// <summary>通知 ID。</summary>
    public int Id { get; set; }

    /// <summary>标题。</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>内容。</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>通知类型。</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>优先级。</summary>
    public string Priority { get; set; } = string.Empty;

    /// <summary>发送者 ID。</summary>
    public int? SenderId { get; set; }

    /// <summary>发送者用户名。</summary>
    public string? SenderName { get; set; }

    /// <summary>是否全局通知。</summary>
    public bool IsGlobal { get; set; }

    /// <summary>是否已读。</summary>
    public bool IsRead { get; set; }

    /// <summary>创建时间。</summary>
    public DateTime CreatedAt { get; set; }
}
