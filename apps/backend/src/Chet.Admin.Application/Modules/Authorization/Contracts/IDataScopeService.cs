namespace Chet.Admin.Application.Modules.Authorization.Contracts;

/// <summary>
/// 解析后的数据范围过滤条件：全部可见，或限定为本人以及若干部门内的数据。
/// </summary>
public sealed class DataScopeFilter
{
    /// <summary>
    /// 指示当前用户是否可访问全部数据（数据权限范围为 All）。
    /// </summary>
    public bool IsAll { get; init; }

    /// <summary>
    /// 指示查询结果是否始终包含当前用户本人的数据，默认为 true。
    /// </summary>
    public bool IncludeSelf { get; init; } = true;

    /// <summary>
    /// 当前用户可访问的部门ID集合；IsAll 为 true 时该集合通常为空。
    /// </summary>
    public IReadOnlySet<int> DepartmentIds { get; init; } = new HashSet<int>();

    /// <summary>
    /// 创建不受部门限制的全量数据范围过滤器。
    /// </summary>
    /// <returns>IsAll 与 IncludeSelf 均为 true 的数据范围过滤器。</returns>
    public static DataScopeFilter All() => new() { IsAll = true, IncludeSelf = true };

    /// <summary>
    /// 创建仅包含本人数据的数据范围过滤器。
    /// </summary>
    /// <returns>IsAll 为 false、IncludeSelf 为 true 且不包含任何部门的数据范围过滤器。</returns>
    public static DataScopeFilter SelfOnly() => new() { IsAll = false, IncludeSelf = true };
}

/// <summary>
/// 数据权限范围服务接口，负责根据用户的角色配置解析其可访问的数据范围。
/// </summary>
public interface IDataScopeService
{
    /// <summary>
    /// 汇总用户所有启用角色的数据范围：任一角色为 All 则全量，否则返回本人 + 各角色授权的部门并集。
    /// </summary>
    Task<DataScopeFilter> ResolveAsync(int userId);
}
