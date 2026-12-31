using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Authorization.Services;

public class RoleService : IRoleService
{
    private static readonly HashSet<string> AllowedDataScopes = new(StringComparer.Ordinal) { "All", "Self", "Dept", "DeptAndChild", "Custom" };

    private readonly IRoleRepository _roleRepository;
    private readonly IMenuRepository _menuRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ILogger<RoleService> _logger;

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

    public async Task<IEnumerable<RoleDto>> GetAllRolesAsync()
    {
        _logger.LogInformation("Getting all roles");
        var roles = await _roleRepository.GetAllAsync();
        return _mapper.Map<IEnumerable<RoleDto>>(roles);
    }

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

    public async Task UpdateRoleAsync(int id, RoleUpdateDto dto)
    {
        _logger.LogInformation("Updating role: {Id}", id);
        var role = await _roleRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(RoleEntity), id);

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

    public async Task DeleteRoleAsync(int id)
    {
        _logger.LogInformation("Deleting role: {Id}", id);
        var role = await _roleRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(RoleEntity), id);

        await BumpRoleUsersTokenVersionAsync(id);
        _roleRepository.Delete(role);
        await _roleRepository.SaveChangesAsync();
    }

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

    public async Task<IEnumerable<MenuDto>> GetRoleMenusAsync(int roleId)
    {
        _logger.LogInformation("Getting menus for role: {RoleId}", roleId);
        var menus = await _menuRepository.GetMenusByRoleIdAsync(roleId);
        return _mapper.Map<IEnumerable<MenuDto>>(menus);
    }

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

    private async Task BumpRoleUsersTokenVersionAsync(int roleId)
    {
        var dbContext = _unitOfWork.DbContext;
        await dbContext.Users
            .Where(user => dbContext.UserRoles.Any(ur => ur.UserId == user.Id && ur.RoleId == roleId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.TokenVersion, user => user.TokenVersion + 1));
    }
}
