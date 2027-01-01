using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Organization.Contracts;
using Chet.Admin.Application.Modules.Organization.Dtos;
using Chet.Admin.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Organization.Services;

/// <summary>
/// 部门服务实现：提供受数据权限约束的部门查询、树形结构构建、分页、创建、更新与删除操作。
/// 所有操作均先解析当前登录用户的数据范围，仅允许访问范围内的部门；范围外的部门按不存在处理。
/// </summary>
public class DepartmentService : IDepartmentService
{
    /// <summary>
    /// 部门仓储，用于部门实体的查询与持久化。
    /// </summary>
    private readonly IDepartmentRepository _departmentRepository;

    /// <summary>
    /// 工作单元，提供数据库上下文与统一保存能力。
    /// </summary>
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>
    /// 对象映射器，用于在部门实体与数据传输对象之间转换。
    /// </summary>
    private readonly IMapper _mapper;

    /// <summary>
    /// 数据权限范围服务，用于解析当前用户可访问的部门范围。
    /// </summary>
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// 当前登录用户访问器，用于获取当前用户ID。
    /// </summary>
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// 日志记录器，用于记录部门操作日志。
    /// </summary>
    private readonly ILogger<DepartmentService> _logger;

    /// <summary>
    /// 初始化部门服务的新实例。
    /// </summary>
    /// <param name="departmentRepository">部门仓储。</param>
    /// <param name="unitOfWork">工作单元。</param>
    /// <param name="mapper">对象映射器。</param>
    /// <param name="dataScopeService">数据权限范围服务。</param>
    /// <param name="currentUser">当前登录用户访问器。</param>
    /// <param name="logger">日志记录器。</param>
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

    /// <summary>
    /// 根据ID获取部门信息，并校验该部门位于当前用户的数据权限范围内。
    /// </summary>
    /// <param name="id">部门ID。</param>
    /// <returns>对应的部门数据传输对象。</returns>
    /// <exception cref="UnauthorizedAccessException">当前用户未登录或登录状态已失效时抛出。</exception>
    /// <exception cref="NotFoundException">指定ID的部门不存在或不在当前用户数据权限范围内时抛出。</exception>
    public async Task<DepartmentDto> GetDepartmentByIdAsync(int id)
    {
        _logger.LogInformation("Getting department by id: {Id}", id);
        var scope = await ResolveScopeAsync();
        var dept = await _departmentRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(DepartmentEntity), id);
        EnsureDepartmentInScope(scope, dept.Id);
        return _mapper.Map<DepartmentDto>(dept);
    }

    /// <summary>
    /// 获取当前用户数据权限范围内的所有部门；数据范围为全量时返回全部部门。
    /// </summary>
    /// <returns>可访问部门的数据传输对象集合。</returns>
    /// <exception cref="UnauthorizedAccessException">当前用户未登录或登录状态已失效时抛出。</exception>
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

    /// <summary>
    /// 获取部门树形结构，以父级ID为 0 的部门为根节点，同级节点按排序值升序排列。
    /// 数据范围受限时会一并包含可访问部门的祖先部门，以保持树形层级完整。
    /// </summary>
    /// <returns>部门树根节点集合。</returns>
    /// <exception cref="UnauthorizedAccessException">当前用户未登录或登录状态已失效时抛出。</exception>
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

    /// <summary>
    /// 分页查询部门列表，支持按编码、名称或负责人关键字模糊过滤，结果按排序值升序返回并受数据权限范围约束。
    /// </summary>
    /// <param name="request">分页请求参数，方法内部会先规范化分页参数。</param>
    /// <returns>当前页部门数据及分页元信息。</returns>
    /// <exception cref="UnauthorizedAccessException">当前用户未登录或登录状态已失效时抛出。</exception>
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

    /// <summary>
    /// 创建部门：校验目标父级部门在当前用户数据权限范围内、编码唯一且父级部门存在。
    /// </summary>
    /// <param name="dto">部门创建信息。</param>
    /// <returns>创建后的部门数据传输对象。</returns>
    /// <exception cref="UnauthorizedAccessException">当前用户未登录或登录状态已失效时抛出。</exception>
    /// <exception cref="BadRequestException">父级部门超出数据权限范围、编码已存在或父级部门不存在时抛出。</exception>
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

    /// <summary>
    /// 更新部门信息：仅允许操作数据权限范围内的部门及其目标父级部门，
    /// 并校验父级部门不能是自身或自身的子孙部门（避免形成循环层级）。
    /// </summary>
    /// <param name="id">要更新的部门ID。</param>
    /// <param name="dto">部门更新信息。</param>
    /// <exception cref="UnauthorizedAccessException">当前用户未登录或登录状态已失效时抛出。</exception>
    /// <exception cref="NotFoundException">指定ID的部门不存在或不在当前用户数据权限范围内时抛出。</exception>
    /// <exception cref="BadRequestException">目标父级部门超出数据权限范围、将部门自身或其后代设置为父级、或指定的父级部门不存在时抛出。</exception>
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

    /// <summary>
    /// 删除部门：校验部门在数据权限范围内、不存在子部门且部门下没有用户，否则禁止删除。
    /// </summary>
    /// <param name="id">要删除的部门ID。</param>
    /// <exception cref="UnauthorizedAccessException">当前用户未登录或登录状态已失效时抛出。</exception>
    /// <exception cref="NotFoundException">指定ID的部门不存在或不在当前用户数据权限范围内时抛出。</exception>
    /// <exception cref="BadRequestException">该部门下仍存在子部门或用户时抛出。</exception>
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

        var dbContext = _unitOfWork.DbContext;
        var hasUsers = await dbContext.Users.AnyAsync(u => u.DepartmentId == id);
        if (hasUsers)
        {
            throw new BadRequestException("该部门下存在用户，请先转移用户");
        }

        _departmentRepository.Delete(dept);
        await _departmentRepository.SaveChangesAsync();
    }

    /// <summary>
    /// 解析当前登录用户的数据权限范围。
    /// </summary>
    /// <returns>当前用户的数据范围过滤条件。</returns>
    /// <exception cref="UnauthorizedAccessException">当前用户未登录或登录状态已失效时抛出。</exception>
    private async Task<DataScopeFilter> ResolveScopeAsync()
    {
        var currentUserId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");
        return await _dataScopeService.ResolveAsync(currentUserId);
    }

    /// <summary>
    /// 校验部门是否位于数据权限范围内；不在范围内时按部门不存在处理，避免泄露无权访问的部门信息。
    /// </summary>
    /// <param name="scope">当前用户的数据范围过滤条件。</param>
    /// <param name="departmentId">待校验的部门ID。</param>
    /// <exception cref="NotFoundException">数据范围非全量且不包含该部门时抛出。</exception>
    private static void EnsureDepartmentInScope(DataScopeFilter scope, int departmentId)
    {
        if (!scope.IsAll && !scope.DepartmentIds.Contains(departmentId))
        {
            throw new NotFoundException(nameof(DepartmentEntity), departmentId);
        }
    }

    /// <summary>
    /// 校验目标父级部门是否位于数据权限范围内；数据范围为全量或未指定父级（parentId 小于等于 0）时直接放行。
    /// </summary>
    /// <param name="scope">当前用户的数据范围过滤条件。</param>
    /// <param name="parentId">目标父级部门ID，0 表示顶级部门。</param>
    /// <exception cref="BadRequestException">数据范围受限且不包含该父级部门时抛出。</exception>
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

    /// <summary>
    /// 收集可访问部门及其全部祖先部门的ID，用于在数据范围受限时保持部门树的层级完整。
    /// </summary>
    /// <param name="allDepartments">全部部门实体集合。</param>
    /// <param name="accessible">当前用户可访问的部门集合。</param>
    /// <returns>可访问部门及其所有祖先部门的ID集合。</returns>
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

    /// <summary>
    /// 根据父级ID递归构建部门树，同级节点按排序值升序排列。
    /// </summary>
    /// <param name="allDepts">全部部门节点集合。</param>
    /// <param name="parentId">当前层级的父级部门ID，根节点为 0。</param>
    /// <returns>指定父级下的部门树节点集合。</returns>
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
