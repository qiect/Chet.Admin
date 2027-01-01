using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Authorization.Services;

/// <summary>
/// 角色服务实现：提供角色查询、分页、创建、更新、删除以及菜单授权与数据权限配置等业务操作。
/// 角色或其授权关系发生变更后会递增受影响用户的 TokenVersion，使已签发的令牌失效以重新加载权限。
/// </summary>
public class RoleService : IRoleService
{
    /// <summary>
    /// 允许配置的数据权限范围标识集合：All、Self、Dept、DeptAndChild、Custom。
    /// </summary>
    private static readonly HashSet<string> AllowedDataScopes = new(StringComparer.Ordinal) { "All", "Self", "Dept", "DeptAndChild", "Custom" };

    /// <summary>
    /// 角色仓储，用于角色实体的查询与持久化。
    /// </summary>
    private readonly IRoleRepository _roleRepository;

    /// <summary>
    /// 菜单仓储，用于查询角色关联的菜单。
    /// </summary>
    private readonly IMenuRepository _menuRepository;

    /// <summary>
    /// 工作单元，提供数据库上下文与统一保存能力。
    /// </summary>
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>
    /// 对象映射器，用于在角色实体与数据传输对象之间转换。
    /// </summary>
    private readonly IMapper _mapper;

    /// <summary>
    /// 日志记录器，用于记录角色操作日志。
    /// </summary>
    private readonly ILogger<RoleService> _logger;

    /// <summary>
    /// 初始化角色服务的新实例。
    /// </summary>
    /// <param name="roleRepository">角色仓储。</param>
    /// <param name="menuRepository">菜单仓储。</param>
    /// <param name="unitOfWork">工作单元。</param>
    /// <param name="mapper">对象映射器。</param>
    /// <param name="logger">日志记录器。</param>
    public RoleService(
        IRoleRepository roleRepository,
        IMenuRepository menuRepository,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        ILogger<RoleService> logger)
    {
        _roleRepository = roleRepository;
        _menuRepository = menuRepository;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _logger = logger;
    }

    /// <summary>
    /// 根据ID获取角色信息，并加载其自定义数据权限部门关联。
    /// </summary>
    /// <param name="id">角色ID。</param>
    /// <returns>对应的角色数据传输对象。</returns>
    /// <exception cref="NotFoundException">指定ID的角色不存在时抛出。</exception>
    public async Task<RoleDto> GetRoleByIdAsync(int id)
    {
        _logger.LogInformation("Getting role by id: {Id}", id);
        var dbContext = _unitOfWork.DbContext;
        var role = await dbContext.Roles.AsNoTracking()
            .Include(r => r.RoleDataScopeDepts)
            .FirstOrDefaultAsync(r => r.Id == id)
            ?? throw new NotFoundException(nameof(RoleEntity), id);
        return _mapper.Map<RoleDto>(role);
    }

    /// <summary>
    /// 获取所有角色并映射为数据传输对象集合。
    /// </summary>
    /// <returns>全部角色的数据传输对象集合。</returns>
    public async Task<IEnumerable<RoleDto>> GetAllRolesAsync()
    {
        _logger.LogInformation("Getting all roles");
        var roles = await _roleRepository.GetAllAsync();
        return _mapper.Map<IEnumerable<RoleDto>>(roles);
    }

    /// <summary>
    /// 分页查询角色列表，支持按角色编码或名称关键字模糊过滤，结果按排序值升序返回。
    /// </summary>
    /// <param name="request">分页请求参数，方法内部会先规范化分页参数。</param>
    /// <returns>当前页角色数据及分页元信息。</returns>
    public async Task<PagedResult<RoleDto>> GetPagedRolesAsync(PagedRequest request)
    {
        _logger.LogInformation("Getting paged roles: Page {PageNumber}, Size {PageSize}", request.PageNumber, request.PageSize);
        request.Normalize();
        var dbContext = _unitOfWork.DbContext;
        var query = dbContext.Roles.AsNoTracking().Include(r => r.RoleDataScopeDepts).AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(r => r.Code.Contains(keyword) || r.Name.Contains(keyword));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderBy(r => r.Sort)
            .Skip(request.Skip)
            .Take(request.PageSize)
            .ToListAsync();
        var roleDtos = _mapper.Map<List<RoleDto>>(items);
        return new PagedResult<RoleDto>(roleDtos, request.PageNumber, request.PageSize, totalCount);
    }

    /// <summary>
    /// 创建角色：校验角色编码唯一性，新建角色的数据权限范围默认设为 Self。
    /// </summary>
    /// <param name="dto">角色创建信息。</param>
    /// <returns>创建后的角色数据传输对象。</returns>
    /// <exception cref="BadRequestException">角色编码已存在时抛出。</exception>
    public async Task<RoleDto> CreateRoleAsync(RoleCreateDto dto)
    {
        _logger.LogInformation("Creating role: {Code}", dto.Code);
        var existingRole = await _roleRepository.GetByCodeAsync(dto.Code);
        if (existingRole != null)
            throw new BadRequestException($"Role code '{dto.Code}' already exists");

        var role = _mapper.Map<RoleEntity>(dto);
        role.DataScope = "Self";
        await _roleRepository.AddAsync(role);
        await _roleRepository.SaveChangesAsync();
        return _mapper.Map<RoleDto>(role);
    }

    /// <summary>
    /// 更新角色信息：若请求中修改了角色编码则先校验其唯一性，若请求中提供了数据权限范围则先校验其有效性；
    /// 当数据权限范围、启用状态或角色编码发生变化时，递增该角色下所有用户的 TokenVersion。
    /// </summary>
    /// <param name="id">要更新的角色ID。</param>
    /// <param name="dto">角色更新信息。</param>
    /// <exception cref="NotFoundException">指定ID的角色不存在时抛出。</exception>
    /// <exception cref="BadRequestException">角色编码已存在、数据权限范围取值无效，或为 Custom 但未提供自定义部门时抛出。</exception>
    public async Task UpdateRoleAsync(int id, RoleUpdateDto dto)
    {
        _logger.LogInformation("Updating role: {Id}", id);
        var role = await _roleRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(RoleEntity), id);

        if (!string.IsNullOrWhiteSpace(dto.Code))
        {
            var existingRole = await _roleRepository.GetByCodeAsync(dto.Code);
            if (existingRole != null && existingRole.Id != id)
            {
                throw new BadRequestException($"Role code '{dto.Code}' already exists");
            }
        }

        var previousDataScope = role.DataScope;
        var previousEnabled = role.IsEnabled;
        var previousCode = role.Code;

        if (dto.DataScope != null)
        {
            EnsureValidDataScope(dto.DataScope, null);
        }

        _mapper.Map(dto, role);
        _roleRepository.Update(role);
        await _roleRepository.SaveChangesAsync();

        if (previousDataScope != role.DataScope || previousEnabled != role.IsEnabled || previousCode != role.Code)
        {
            await BumpRoleUsersTokenVersionAsync(id);
        }
    }

    /// <summary>
    /// 删除角色：先递增该角色下所有用户的 TokenVersion 使权限立即失效，再删除角色。
    /// </summary>
    /// <param name="id">要删除的角色ID。</param>
    /// <exception cref="NotFoundException">指定ID的角色不存在时抛出。</exception>
    public async Task DeleteRoleAsync(int id)
    {
        _logger.LogInformation("Deleting role: {Id}", id);
        var role = await _roleRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(RoleEntity), id);

        await BumpRoleUsersTokenVersionAsync(id);
        _roleRepository.Delete(role);
        await _roleRepository.SaveChangesAsync();
    }

    /// <summary>
    /// 为角色分配菜单权限：以传入的菜单ID集合整体替换角色原有菜单关联，随后递增该角色用户的 TokenVersion。
    /// </summary>
    /// <param name="roleId">角色ID。</param>
    /// <param name="menuIds">要授予该角色的菜单ID集合。</param>
    /// <exception cref="NotFoundException">指定ID的角色不存在时抛出。</exception>
    public async Task AssignMenusAsync(int roleId, List<int> menuIds)
    {
        _logger.LogInformation("Assigning menus to role: {RoleId}", roleId);
        _ = await _roleRepository.GetByIdAsync(roleId)
            ?? throw new NotFoundException(nameof(RoleEntity), roleId);

        var dbContext = _unitOfWork.DbContext;
        var existing = await dbContext.RoleMenus.Where(rm => rm.RoleId == roleId).ToListAsync();
        dbContext.RoleMenus.RemoveRange(existing);

        foreach (var menuId in menuIds)
        {
            await dbContext.RoleMenus.AddAsync(new RoleMenuEntity { RoleId = roleId, MenuId = menuId });
        }

        await _unitOfWork.SaveChangesAsync();
        await BumpRoleUsersTokenVersionAsync(roleId);
    }

    /// <summary>
    /// 获取指定角色已分配的菜单列表。
    /// </summary>
    /// <param name="roleId">角色ID。</param>
    /// <returns>该角色关联的菜单数据传输对象集合。</returns>
    public async Task<IEnumerable<MenuDto>> GetRoleMenusAsync(int roleId)
    {
        _logger.LogInformation("Getting menus for role: {RoleId}", roleId);
        var menus = await _menuRepository.GetMenusByRoleIdAsync(roleId);
        return _mapper.Map<IEnumerable<MenuDto>>(menus);
    }

    /// <summary>
    /// 更新角色数据权限范围：校验范围合法性，重新写入自定义部门关联（仅 Custom 且提供了部门ID时保存），
    /// 最后递增该角色下所有用户的 TokenVersion。
    /// </summary>
    /// <param name="roleId">角色ID。</param>
    /// <param name="dataScope">数据权限范围标识，可选值：All、Self、Dept、DeptAndChild、Custom。</param>
    /// <param name="customDeptIds">自定义数据权限范围的部门ID集合；非 Custom 范围或为空时忽略。</param>
    /// <exception cref="BadRequestException">数据权限范围取值无效，或 Custom 范围未指定任何部门时抛出。</exception>
    /// <exception cref="NotFoundException">指定ID的角色不存在时抛出。</exception>
    public async Task UpdateDataScopeAsync(int roleId, string dataScope, List<int>? customDeptIds)
    {
        _logger.LogInformation("Updating data scope for role: {RoleId}, Scope: {DataScope}", roleId, dataScope);
        EnsureValidDataScope(dataScope, customDeptIds);

        var role = await _roleRepository.GetByIdAsync(roleId)
            ?? throw new NotFoundException(nameof(RoleEntity), roleId);
        role.DataScope = dataScope;
        _roleRepository.Update(role);

        var dbContext = _unitOfWork.DbContext;
        var existing = await dbContext.RoleDataScopeDepts.Where(rd => rd.RoleId == roleId).ToListAsync();
        dbContext.RoleDataScopeDepts.RemoveRange(existing);

        if (dataScope == "Custom" && customDeptIds is { Count: > 0 })
        {
            foreach (var deptId in customDeptIds.Distinct())
            {
                await dbContext.RoleDataScopeDepts.AddAsync(new RoleDataScopeDeptEntity { RoleId = roleId, DepartmentId = deptId });
            }
        }

        await _unitOfWork.SaveChangesAsync();
        await BumpRoleUsersTokenVersionAsync(roleId);
    }

    /// <summary>
    /// 校验数据权限范围是否受支持；当范围为 Custom 时要求至少指定一个自定义部门。
    /// </summary>
    /// <param name="dataScope">待校验的数据权限范围标识。</param>
    /// <param name="customDeptIds">自定义部门ID集合，仅在范围为 Custom 时参与校验。</param>
    /// <exception cref="BadRequestException">数据权限范围取值无效，或 Custom 范围未指定任何部门时抛出。</exception>
    private static void EnsureValidDataScope(string dataScope, IReadOnlyCollection<int>? customDeptIds)
    {
        if (!AllowedDataScopes.Contains(dataScope))
        {
            throw new BadRequestException("无效的数据权限范围");
        }

        if (dataScope == "Custom" && (customDeptIds is null || customDeptIds.Count == 0))
        {
            throw new BadRequestException("自定义数据权限必须至少指定一个部门");
        }
    }

    /// <summary>
    /// 以批量更新的方式递增拥有指定角色的所有用户的 TokenVersion，使其权限立即失效。
    /// </summary>
    /// <param name="roleId">角色ID。</param>
    /// <returns>表示异步更新操作的任务。</returns>
    private async Task BumpRoleUsersTokenVersionAsync(int roleId)
    {
        var dbContext = _unitOfWork.DbContext;
        await dbContext.Users
            .Where(user => dbContext.UserRoles.Any(ur => ur.UserId == user.Id && ur.RoleId == roleId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.TokenVersion, user => user.TokenVersion + 1));
    }
}
