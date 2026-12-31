namespace Chet.Admin.Domain;

/// <summary>
/// 领域实体基类：统一主键与 UTC 时间戳字段。
/// </summary>
public abstract class BaseEntity
{
    /// <summary>实体主键，由数据库自增生成。</summary>
    public int Id { get; set; }

    /// <summary>首次写入数据库的时间（UTC）。</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>最后一次修改的时间（UTC）。</summary>
    public DateTime UpdatedAt { get; set; }
}
