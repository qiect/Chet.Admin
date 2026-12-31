namespace Chet.Admin.Application.Modules.SystemSettings.Dtos.Notification;

/// <summary>
/// 创建通知 DTO。
/// </summary>
public class CreateNotificationDto
{
    /// <summary>标题。</summary>
    public required string Title { get; set; }

    /// <summary>内容。</summary>
    public required string Content { get; set; }

    /// <summary>通知类型。</summary>
    public string Type { get; set; } = "Notification";

    /// <summary>优先级。</summary>
    public string Priority { get; set; } = "Normal";

    /// <summary>是否全局通知。</summary>
    public bool IsGlobal { get; set; }

    /// <summary>接收用户 ID 列表。</summary>
    public List<int>? RecipientUserIds { get; set; }
}
