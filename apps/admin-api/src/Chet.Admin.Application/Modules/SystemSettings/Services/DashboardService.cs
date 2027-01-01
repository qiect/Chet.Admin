using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.SystemSettings.Contracts;
using Chet.Admin.Domain.Audit;
using Chet.Admin.Domain.Identity;
using Chet.Admin.Domain.Organization;
using Chet.Admin.Application.Modules.SystemSettings.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.SystemSettings.Services;

/// <summary>
/// 仪表盘服务实现
/// </summary>
public class DashboardService : IDashboardService
{
    /// <summary>
    /// 应用数据库上下文，用于统计用户、角色、菜单、部门数量及查询审计日志。
    /// </summary>
    private readonly IApplicationDbContext _dbContext;

    /// <summary>
    /// 日志记录器，用于记录仪表盘服务的运行日志。
    /// </summary>
    private readonly ILogger<DashboardService> _logger;

    /// <summary>
    /// 初始化仪表盘服务的新实例。
    /// </summary>
    /// <param name="dbContext">应用数据库上下文。</param>
    /// <param name="logger">日志记录器。</param>
    public DashboardService(IApplicationDbContext dbContext, ILogger<DashboardService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// 获取仪表盘统计数据
    /// </summary>
    /// <returns>包含用户、角色、菜单、部门数量及今日登录、活跃用户数的统计对象</returns>
    public async Task<DashboardStatsDto> GetStatsAsync()
    {
        var today = DateTime.UtcNow.Date;

        var userCount = await _dbContext.Users.CountAsync();
        var roleCount = await _dbContext.Roles.CountAsync();
        var menuCount = await _dbContext.Menus.CountAsync();
        var deptCount = await _dbContext.Departments.CountAsync();

        var todayLoginCount = await _dbContext.AuditLogs
            .Where(x => x.Action == "Login" && x.OperatedAt >= today)
            .CountAsync();

        var sevenDaysAgo = DateTime.UtcNow.AddDays(-7);
        var activeUserCount = await _dbContext.AuditLogs
            // 匿名请求的审计日志 UserId 为 0，必须排除，否则活跃用户数会被虚高
            .Where(x => x.OperatedAt >= sevenDaysAgo && x.UserId > 0)
            .Select(x => x.UserId)
            .Distinct()
            .CountAsync();

        return new DashboardStatsDto
        {
            UserCount = userCount,
            RoleCount = roleCount,
            MenuCount = menuCount,
            DepartmentCount = deptCount,
            TodayLoginCount = todayLoginCount,
            ActiveUserCount = activeUserCount,
        };
    }

    /// <summary>
    /// 获取登录趋势数据
    /// </summary>
    /// <param name="days">统计天数，默认7天</param>
    /// <returns>登录趋势数据</returns>
    public async Task<DashboardTrendDto> GetTrendAsync(int days = 7)
    {
        days = Math.Clamp(days, 1, 90);

        var today = DateTime.UtcNow.Date;
        var startDate = today.AddDays(-(days - 1));

        // 一次查询取出区间内的登录时间，再在内存中按天聚合，避免逐天查询数据库
        var loginTimes = await _dbContext.AuditLogs
            .AsNoTracking()
            .Where(x => x.Action == "Login" && x.OperatedAt >= startDate)
            .Select(x => x.OperatedAt)
            .ToListAsync();

        var loginCounts = loginTimes
            .GroupBy(t => t.Date)
            .ToDictionary(g => g.Key, g => g.Count());

        var items = new List<TrendItem>(days);
        for (int i = days - 1; i >= 0; i--)
        {
            var date = today.AddDays(-i);

            items.Add(new TrendItem
            {
                Date = date.ToString("MM-dd"),
                RegisterCount = 0,
                LoginCount = loginCounts.GetValueOrDefault(date, 0),
            });
        }

        return new DashboardTrendDto { Items = items };
    }

    /// <summary>
    /// 获取最近的审计日志列表
    /// </summary>
    /// <param name="count">获取的记录数，默认10条</param>
    /// <returns>最近审计日志列表</returns>
    public async Task<List<RecentLogItem>> GetRecentLogsAsync(int count = 10)
    {
        return await _dbContext.AuditLogs
            .AsNoTracking()
            .OrderByDescending(x => x.OperatedAt)
            .Take(count)
            .Select(x => new RecentLogItem
            {
                Id = x.Id,
                UserName = x.UserName,
                Action = x.Action,
                Module = x.Module,
                Description = x.Description,
                OperatedAt = x.OperatedAt,
            })
            .ToListAsync();
    }
}
