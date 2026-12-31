using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Authorization.Services;

/// <summary>
/// 数据权限范围服务实现：基于用户已启用角色的数据权限配置，计算可访问的部门集合。
/// </summary>
public class DataScopeService : IDataScopeService
{
    /// <summary>
    /// 应用数据库上下文，用于查询用户角色、部门层级及角色自定义部门关联数据。
    /// </summary>
    private readonly IApplicationDbContext _dbContext;

    /// <summary>
    /// 日志记录器，用于记录数据范围解析结果。
    /// </summary>
    private readonly ILogger<DataScopeService> _logger;

    /// <summary>
    /// 初始化数据权限范围服务的新实例。
    /// </summary>
    /// <param name="dbContext">应用数据库上下文，用于查询用户、角色与部门数据。</param>
    /// <param name="logger">日志记录器，用于记录数据范围解析结果。</param>
    public DataScopeService(IApplicationDbContext dbContext, ILogger<DataScopeService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// 解析指定用户的数据权限范围：没有任何启用角色时仅返回本人数据；任一启用角色为 All 时返回全量范围；
    /// 否则合并各角色的 Dept、DeptAndChild 与 Custom 授权部门，并始终包含本人数据。
    /// </summary>
    /// <param name="userId">要解析数据范围的用户ID。</param>
    /// <returns>解析后的数据范围过滤条件，包含是否全量及可访问的部门ID集合。</returns>
    public async Task<DataScopeFilter> ResolveAsync(int userId)
    {
        var roles = await _dbContext.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(_dbContext.Roles.AsNoTracking().Where(r => r.IsEnabled), ur => ur.RoleId, r => r.Id, (ur, r) => new { r.Id, r.DataScope })
            .ToListAsync();

        if (roles.Count == 0)
        {
            return DataScopeFilter.SelfOnly();
        }

        if (roles.Any(role => role.DataScope == "All"))
        {
            return DataScopeFilter.All();
        }

        var userDepartmentId = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.DepartmentId)
            .FirstOrDefaultAsync();

        var departmentIds = new HashSet<int>();
        var needsChildren = roles.Any(role => role.DataScope == "DeptAndChild");

        if (needsChildren && userDepartmentId.HasValue)
        {
            departmentIds.Add(userDepartmentId.Value);
            await AddDepartmentSubtreeAsync(userDepartmentId.Value, departmentIds);
        }

        foreach (var role in roles)
        {
            switch (role.DataScope)
            {
                case "Dept":
                    if (userDepartmentId.HasValue)
                    {
                        departmentIds.Add(userDepartmentId.Value);
                    }
                    break;

                case "Custom":
                    var customDepartmentIds = await _dbContext.RoleDataScopeDepts
                        .AsNoTracking()
                        .Where(item => item.RoleId == role.Id)
                        .Select(item => item.DepartmentId)
                        .ToListAsync();
                    foreach (var departmentId in customDepartmentIds)
                    {
                        departmentIds.Add(departmentId);
                    }
                    break;
            }
        }

        _logger.LogInformation("Resolved data scope for user {UserId}: {DepartmentCount} department(s)", userId, departmentIds.Count);

        return new DataScopeFilter
        {
            IsAll = false,
            IncludeSelf = true,
            DepartmentIds = departmentIds,
        };
    }

    /// <summary>
    /// 按层级广度优先收集指定部门的所有子孙部门ID，并将其加入已访问集合。
    /// </summary>
    /// <param name="rootDepartmentId">起始部门ID。</param>
    /// <param name="visited">已访问部门ID集合，遍历时会就地追加新发现的部门ID。</param>
    /// <returns>表示异步遍历操作的任务。</returns>
    private async Task AddDepartmentSubtreeAsync(int rootDepartmentId, HashSet<int> visited)
    {
        var frontier = new List<int> { rootDepartmentId };

        while (frontier.Count > 0)
        {
            var children = await _dbContext.Departments
                .AsNoTracking()
                .Where(department => frontier.Contains(department.ParentId))
                .Select(department => department.Id)
                .ToListAsync();

            frontier = children.Where(visited.Add).ToList();
        }
    }
}
