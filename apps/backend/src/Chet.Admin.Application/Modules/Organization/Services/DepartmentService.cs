using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Organization.Contracts;
using Chet.Admin.Application.Modules.Organization.Dtos;
using Chet.Admin.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Organization.Services;

public class DepartmentService : IDepartmentService
{
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<DepartmentService> _logger;

    public DepartmentService(
        IDepartmentRepository departmentRepository,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILogger<DepartmentService> logger)
    {
        _departmentRepository = departmentRepository;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<DepartmentDto> GetDepartmentByIdAsync(int id)
    {
        _logger.LogInformation("Getting department by id: {Id}", id);
        var scope = await ResolveScopeAsync();
        var dept = await _departmentRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(DepartmentEntity), id);
        EnsureDepartmentInScope(scope, dept.Id);
        return _mapper.Map<DepartmentDto>(dept);
    }

    public async Task<IEnumerable<DepartmentDto>> GetAllDepartmentsAsync()
    {
        _logger.LogInformation("Getting all departments");
        var scope = await ResolveScopeAsync();
        var departments = await _departmentRepository.GetAllAsync();
        if (!scope.IsAll)
        {
            departments = departments.Where(d => scope.DepartmentIds.Contains(d.Id));
        }

        return _mapper.Map<IEnumerable<DepartmentDto>>(departments);
    }

    public async Task<IEnumerable<DepartmentTreeDto>> GetDepartmentTreeAsync()
    {
        _logger.LogInformation("Getting department tree");
        var scope = await ResolveScopeAsync();
        var departments = (await _departmentRepository.GetAllAsync()).ToList();
        if (!scope.IsAll)
        {
            var includedIds = CollectAncestors(departments, departments.Where(d => scope.DepartmentIds.Contains(d.Id)));
            departments = departments.Where(d => includedIds.Contains(d.Id)).ToList();
        }

        var deptDtos = _mapper.Map<List<DepartmentTreeDto>>(departments);
        return BuildDepartmentTree(deptDtos, 0);
    }

    public async Task<PagedResult<DepartmentDto>> GetPagedDepartmentsAsync(PagedRequest request)
    {
        _logger.LogInformation("Getting paged departments: Page {PageNumber}, Size {PageSize}", request.PageNumber, request.PageSize);
        request.Normalize();
        var scope = await ResolveScopeAsync();
        var dbContext = _unitOfWork.DbContext;
        var query = dbContext.Departments.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(d => d.Code.Contains(keyword) || d.Name.Contains(keyword) || (d.Leader != null && d.Leader.Contains(keyword)));
        }

        if (!scope.IsAll)
        {
            var departmentIds = scope.DepartmentIds.ToList();
            query = query.Where(d => departmentIds.Contains(d.Id));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderBy(d => d.Sort)
            .Skip(request.Skip)
            .Take(request.PageSize)
            .ToListAsync();
        var deptDtos = _mapper.Map<List<DepartmentDto>>(items);
        return new PagedResult<DepartmentDto>(deptDtos, request.PageNumber, request.PageSize, totalCount);
    }

    public async Task<DepartmentDto> CreateDepartmentAsync(DepartmentCreateDto dto)
    {
        _logger.LogInformation("Creating department: {Code}", dto.Code);
        var scope = await ResolveScopeAsync();
        EnsureParentInScope(scope, dto.ParentId);

        var existing = await _departmentRepository.GetByCodeAsync(dto.Code);
        if (existing != null)
            throw new BadRequestException($"Department code '{dto.Code}' already exists");
        if (dto.ParentId > 0 && await _departmentRepository.GetByIdAsync(dto.ParentId) == null)
        {
            throw new BadRequestException("父级部门不存在");
        }

        var dept = _mapper.Map<DepartmentEntity>(dto);
        await _departmentRepository.AddAsync(dept);
        await _departmentRepository.SaveChangesAsync();
        return _mapper.Map<DepartmentDto>(dept);
    }

    public async Task UpdateDepartmentAsync(int id, DepartmentUpdateDto dto)
    {
        _logger.LogInformation("Updating department: {Id}", id);
        var scope = await ResolveScopeAsync();
        var dept = await _departmentRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(DepartmentEntity), id);
        EnsureDepartmentInScope(scope, dept.Id);
        EnsureParentInScope(scope, dto.ParentId ?? 0);

        if (dto.ParentId is > 0)
        {
            var parentId = dto.ParentId.Value;
            if (parentId == id)
            {
                throw new BadRequestException("不能将部门自身设置为父级部门");
            }

            var allDepts = (await _departmentRepository.GetAllAsync()).ToList();
            if (!allDepts.Any(d => d.Id == parentId))
            {
                throw new BadRequestException("父级部门不存在");
            }

            var currentId = parentId;
            while (currentId > 0)
            {
                if (currentId == id)
                {
                    throw new BadRequestException("不能将部门移动到其子级部门下");
                }

                currentId = allDepts.FirstOrDefault(d => d.Id == currentId)?.ParentId ?? 0;
            }
        }

        _mapper.Map(dto, dept);
        _departmentRepository.Update(dept);
        await _departmentRepository.SaveChangesAsync();
    }

    public async Task DeleteDepartmentAsync(int id)
    {
        _logger.LogInformation("Deleting department: {Id}", id);
        var scope = await ResolveScopeAsync();
        var dept = await _departmentRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(DepartmentEntity), id);
        EnsureDepartmentInScope(scope, dept.Id);

        var children = await _departmentRepository.GetByParentIdAsync(id);
        if (children.Any())
        {
            throw new BadRequestException("请先删除该部门下的子部门");
        }

        _departmentRepository.Delete(dept);
        await _departmentRepository.SaveChangesAsync();
    }

    private async Task<DataScopeFilter> ResolveScopeAsync()
    {
        var currentUserId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");
        return await _dataScopeService.ResolveAsync(currentUserId);
    }

    private static void EnsureDepartmentInScope(DataScopeFilter scope, int departmentId)
    {
        if (!scope.IsAll && !scope.DepartmentIds.Contains(departmentId))
        {
            throw new NotFoundException(nameof(DepartmentEntity), departmentId);
        }
    }

    private static void EnsureParentInScope(DataScopeFilter scope, int parentId)
    {
        if (scope.IsAll || parentId <= 0)
        {
            return;
        }

        if (!scope.DepartmentIds.Contains(parentId))
        {
            throw new BadRequestException("无权操作所选上级部门");
        }
    }

    private static HashSet<int> CollectAncestors(IEnumerable<DepartmentEntity> allDepartments, IEnumerable<DepartmentEntity> accessible)
    {
        var byId = allDepartments.ToDictionary(d => d.Id);
        var includedIds = new HashSet<int>();

        foreach (var department in accessible)
        {
            var current = department;
            while (current != null && includedIds.Add(current.Id))
            {
                current = current.ParentId > 0 && byId.TryGetValue(current.ParentId, out var parent) ? parent : null;
            }
        }

        return includedIds;
    }

    private static IEnumerable<DepartmentTreeDto> BuildDepartmentTree(List<DepartmentTreeDto> allDepts, int parentId)
    {
        return allDepts
            .Where(d => d.ParentId == parentId)
            .OrderBy(d => d.Sort)
            .Select(d =>
            {
                d.Children = BuildDepartmentTree(allDepts, d.Id).ToList();
                return d;
            })
            .ToList();
    }
}
