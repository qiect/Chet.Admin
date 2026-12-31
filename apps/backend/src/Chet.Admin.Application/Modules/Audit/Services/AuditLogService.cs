using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Modules.Audit.Contracts;
using Chet.Admin.Application.Modules.Audit.Dtos;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Audit.Services;

public class AuditLogService : IAuditLogService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<AuditLogService> _logger;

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
