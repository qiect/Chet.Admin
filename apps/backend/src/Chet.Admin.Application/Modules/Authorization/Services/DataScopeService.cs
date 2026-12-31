using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Authorization.Services;

public class DataScopeService : IDataScopeService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ILogger<DataScopeService> _logger;

    public DataScopeService(IApplicationDbContext dbContext, ILogger<DataScopeService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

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
