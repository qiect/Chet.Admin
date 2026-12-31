namespace Chet.Admin.Application.Modules.Authorization.Contracts;

/// <summary>
/// 解析后的数据范围过滤条件：全部可见，或限定为本人以及若干部门内的数据。
/// </summary>
public sealed class DataScopeFilter
{
    public bool IsAll { get; init; }

    public bool IncludeSelf { get; init; } = true;

    public IReadOnlySet<int> DepartmentIds { get; init; } = new HashSet<int>();

    public static DataScopeFilter All() => new() { IsAll = true, IncludeSelf = true };

    public static DataScopeFilter SelfOnly() => new() { IsAll = false, IncludeSelf = true };
}

public interface IDataScopeService
{
    /// <summary>
    /// 汇总用户所有启用角色的数据范围：任一角色为 All 则全量，否则返回本人 + 各角色授权的部门并集。
    /// </summary>
    Task<DataScopeFilter> ResolveAsync(int userId);
}
