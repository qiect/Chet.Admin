using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Modules.Audit.Contracts;
using Chet.Admin.Application.Modules.Audit.Dtos;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Audit.Services;

/// <summary>
/// 审计日志服务实现，提供审计日志的分页查询、写入与按时间清理功能。
/// </summary>
/// <remarks>
/// 查询结果受当前用户数据范围约束：非全局范围时仅返回当前用户及其可见部门用户的日志。
/// </remarks>
public class AuditLogService : IAuditLogService
{
    /// <summary>
    /// 应用数据库上下文
    /// </summary>
    private readonly IApplicationDbContext _dbContext;

    /// <summary>
    /// 对象映射器
    /// </summary>
    private readonly IMapper _mapper;

    /// <summary>
    /// 数据权限服务，用于解析当前用户可见的数据范围
    /// </summary>
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// 当前登录用户访问器
    /// </summary>
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// 日志记录器
    /// </summary>
    private readonly ILogger<AuditLogService> _logger;

    /// <summary>
    /// 初始化审计日志服务
    /// </summary>
    /// <param name="dbContext">应用数据库上下文</param>
    /// <param name="mapper">对象映射器</param>
    /// <param name="dataScopeService">数据权限服务</param>
    /// <param name="currentUser">当前登录用户访问器</param>
    /// <param name="logger">日志记录器</param>
    public AuditLogService(
        IApplicationDbContext dbContext,
        IMapper mapper,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILogger<AuditLogService> logger)
    {
        _dbContext = dbContext;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _logger = logger;
    }

    /// <summary>
    /// 分页查询审计日志，支持按用户、模块、操作类型、时间范围与关键字筛选，并按操作时间倒序返回。
    /// 非全局数据范围下仅能查看当前用户及可见部门用户的日志。
    /// </summary>
    /// <param name="request">审计日志分页请求参数，方法内会先规范化分页参数</param>
    /// <returns>审计日志分页结果</returns>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    public async Task<PagedResult<AuditLogDto>> GetPagedAuditLogsAsync(AuditLogPagedRequest request)
    {
        request.Normalize();
        var currentUserId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");
        var scope = await _dataScopeService.ResolveAsync(currentUserId);

        var query = _dbContext.AuditLogs.AsNoTracking().AsQueryable();

        if (!scope.IsAll)
        {
            var departmentIds = scope.DepartmentIds.ToList();
            var allowedUserIds = await _dbContext.Users.AsNoTracking()
                .Where(user => (scope.IncludeSelf && user.Id == currentUserId)
                    || (user.DepartmentId.HasValue && departmentIds.Contains(user.DepartmentId.Value)))
                .Select(user => user.Id)
                .ToListAsync();
            query = query.Where(log => allowedUserIds.Contains(log.UserId));
        }

        if (request.UserId.HasValue)
            query = query.Where(x => x.UserId == request.UserId.Value);
        if (!string.IsNullOrWhiteSpace(request.Module))
            query = query.Where(x => x.Module == request.Module);
        if (!string.IsNullOrWhiteSpace(request.Action))
            query = query.Where(x => x.Action == request.Action);
        if (request.StartTime.HasValue)
            query = query.Where(x => x.OperatedAt >= request.StartTime.Value);
        if (request.EndTime.HasValue)
            query = query.Where(x => x.OperatedAt <= request.EndTime.Value);
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x => x.UserName.Contains(keyword) || x.Description.Contains(keyword) || x.RequestPath.Contains(keyword));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.OperatedAt)
            .Skip(request.Skip)
            .Take(request.PageSize)
            .ToListAsync();
        var dtos = _mapper.Map<List<AuditLogDto>>(items);
        return new PagedResult<AuditLogDto>(dtos, request.PageNumber, request.PageSize, totalCount);
    }

    /// <summary>
    /// 写入一条审计日志。写入失败时仅记录错误日志，不向调用方抛出异常，避免影响主业务流程。
    /// </summary>
    /// <param name="auditLog">待写入的审计日志数据</param>
    public async Task LogAsync(AuditLogDto auditLog)
    {
        try
        {
            var entity = _mapper.Map<AuditLogEntity>(auditLog);
            _dbContext.AuditLogs.Add(entity);
            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to write audit log");
        }
    }

    /// <summary>
    /// 删除操作时间早于指定时间的审计日志，没有匹配记录时不执行保存。
    /// </summary>
    /// <param name="before">截止时间（不含），早于该时间的日志将被清除</param>
    public async Task ClearBeforeAsync(DateTime before)
    {
        var count = await _dbContext.AuditLogs.Where(x => x.OperatedAt < before).CountAsync();
        if (count > 0)
        {
            _dbContext.AuditLogs.RemoveRange(_dbContext.AuditLogs.Where(x => x.OperatedAt < before));
            await _dbContext.SaveChangesAsync();
        }
    }
}
