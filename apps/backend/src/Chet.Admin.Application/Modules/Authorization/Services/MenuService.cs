using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Authorization.Services;

/// <summary>
/// 菜单服务实现：提供菜单查询、树形结构构建、分页、创建、更新与删除等业务操作。
/// 更新或删除菜单后会递增所有用户的 TokenVersion，使已签发的令牌失效以重新加载权限。
/// </summary>
public class MenuService : IMenuService
{
    /// <summary>
    /// 菜单仓储，用于菜单实体的查询与持久化。
    /// </summary>
    private readonly IMenuRepository _menuRepository;

    /// <summary>
    /// 工作单元，提供数据库上下文与统一保存能力。
    /// </summary>
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>
    /// 对象映射器，用于在菜单实体与数据传输对象之间转换。
    /// </summary>
    private readonly IMapper _mapper;

    /// <summary>
    /// 日志记录器，用于记录菜单操作日志。
    /// </summary>
    private readonly ILogger<MenuService> _logger;

    /// <summary>
    /// 初始化菜单服务的新实例。
    /// </summary>
    /// <param name="menuRepository">菜单仓储。</param>
    /// <param name="unitOfWork">工作单元。</param>
    /// <param name="mapper">对象映射器。</param>
    /// <param name="logger">日志记录器。</param>
    public MenuService(
        IMenuRepository menuRepository,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        ILogger<MenuService> logger)
    {
        _menuRepository = menuRepository;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _logger = logger;
    }

    /// <summary>
    /// 根据ID获取菜单信息并映射为数据传输对象。
    /// </summary>
    /// <param name="id">菜单ID。</param>
    /// <returns>对应的菜单数据传输对象。</returns>
    /// <exception cref="NotFoundException">指定ID的菜单不存在时抛出。</exception>
    public async Task<MenuDto> GetMenuByIdAsync(int id)
    {
        _logger.LogInformation("Getting menu by id: {Id}", id);
        var menu = await _menuRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(MenuEntity), id);
        return _mapper.Map<MenuDto>(menu);
    }

    /// <summary>
    /// 获取所有菜单并映射为数据传输对象集合。
    /// </summary>
    /// <returns>全部菜单的数据传输对象集合。</returns>
    public async Task<IEnumerable<MenuDto>> GetAllMenusAsync()
    {
        _logger.LogInformation("Getting all menus");
        var menus = await _menuRepository.GetAllAsync();
        return _mapper.Map<IEnumerable<MenuDto>>(menus);
    }

    /// <summary>
    /// 获取完整菜单树，以父级ID为 0 的菜单为根节点，同级节点按排序值升序排列。
    /// </summary>
    /// <returns>菜单树根节点集合。</returns>
    public async Task<IEnumerable<MenuTreeDto>> GetMenuTreeAsync()
    {
        _logger.LogInformation("Getting menu tree");
        var menus = await _menuRepository.GetAllAsync();
        var menuDtos = _mapper.Map<List<MenuTreeDto>>(menus);
        return BuildMenuTree(menuDtos, 0);
    }

    /// <summary>
    /// 获取指定用户的菜单树：仅包含用户被授权的菜单及其所有祖先菜单；用户无任何授权菜单时返回空集合。
    /// </summary>
    /// <param name="userId">目标用户ID。</param>
    /// <returns>用户可见的菜单树根节点集合。</returns>
    public async Task<IEnumerable<MenuTreeDto>> GetMyMenuTreeAsync(int userId)
    {
        _logger.LogInformation("Getting menu tree for user: {UserId}", userId);
        var allMenus = (await _menuRepository.GetAllAsync()).ToList();
        var userMenus = (await _menuRepository.GetMenusByUserIdAsync(userId)).ToList();
        if (userMenus.Count == 0)
        {
            return [];
        }

        var includedIds = new HashSet<int>();
        var menuById = allMenus.ToDictionary(m => m.Id);
        foreach (var menu in userMenus)
        {
            var current = menu;
            while (current != null && includedIds.Add(current.Id))
            {
                if (current.ParentId > 0 && menuById.TryGetValue(current.ParentId, out var parent))
                {
                    current = parent;
                }
                else
                {
                    break;
                }
            }
        }

        var filteredMenus = allMenus.Where(m => includedIds.Contains(m.Id)).ToList();
        var menuDtos = _mapper.Map<List<MenuTreeDto>>(filteredMenus);
        return BuildMenuTree(menuDtos, 0);
    }

    /// <summary>
    /// 分页查询菜单列表，支持按名称或路径关键字模糊过滤，结果按排序值升序返回。
    /// </summary>
    /// <param name="request">分页请求参数，方法内部会先规范化分页参数。</param>
    /// <returns>当前页菜单数据及分页元信息。</returns>
    public async Task<PagedResult<MenuDto>> GetPagedMenusAsync(PagedRequest request)
    {
        _logger.LogInformation("Getting paged menus: Page {PageNumber}, Size {PageSize}", request.PageNumber, request.PageSize);
        request.Normalize();
        var dbContext = _unitOfWork.DbContext;
        var query = dbContext.Menus.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(m => m.Name.Contains(keyword) || m.Path.Contains(keyword));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderBy(m => m.Sort)
            .Skip(request.Skip)
            .Take(request.PageSize)
            .ToListAsync();
        var menuDtos = _mapper.Map<List<MenuDto>>(items);
        return new PagedResult<MenuDto>(menuDtos, request.PageNumber, request.PageSize, totalCount);
    }

    /// <summary>
    /// 创建菜单；当指定了父级菜单（ParentId 大于 0）时校验父级菜单是否存在。
    /// </summary>
    /// <param name="dto">菜单创建信息。</param>
    /// <returns>创建后的菜单数据传输对象。</returns>
    /// <exception cref="BadRequestException">指定的父级菜单不存在时抛出。</exception>
    public async Task<MenuDto> CreateMenuAsync(MenuCreateDto dto)
    {
        _logger.LogInformation("Creating menu: {Name}", dto.Name);
        if (dto.ParentId > 0 && await _menuRepository.GetByIdAsync(dto.ParentId) == null)
        {
            throw new BadRequestException("父级菜单不存在");
        }

        var menu = _mapper.Map<MenuEntity>(dto);
        await _menuRepository.AddAsync(menu);
        await _menuRepository.SaveChangesAsync();
        return _mapper.Map<MenuDto>(menu);
    }

    /// <summary>
    /// 更新菜单信息：校验父级菜单不能是自身或自身的子孙菜单（避免形成循环层级），
    /// 保存后递增所有用户的 TokenVersion 以刷新权限。
    /// </summary>
    /// <param name="id">要更新的菜单ID。</param>
    /// <param name="dto">菜单更新信息。</param>
    /// <exception cref="NotFoundException">指定ID的菜单不存在时抛出。</exception>
    /// <exception cref="BadRequestException">将菜单自身或其后代设置为父级、或指定的父级菜单不存在时抛出。</exception>
    public async Task UpdateMenuAsync(int id, MenuUpdateDto dto)
    {
        _logger.LogInformation("Updating menu: {Id}", id);
        var menu = await _menuRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(MenuEntity), id);

        if (dto.ParentId is > 0)
        {
            var parentId = dto.ParentId.Value;
            if (parentId == id)
            {
                throw new BadRequestException("不能将菜单自身设置为父级菜单");
            }

            var allMenus = (await _menuRepository.GetAllAsync()).ToList();
            if (!allMenus.Any(m => m.Id == parentId))
            {
                throw new BadRequestException("父级菜单不存在");
            }

            var currentId = parentId;
            while (currentId > 0)
            {
                if (currentId == id)
                {
                    throw new BadRequestException("不能将菜单移动到其子级菜单下");
                }

                currentId = allMenus.FirstOrDefault(m => m.Id == currentId)?.ParentId ?? 0;
            }
        }

        _mapper.Map(dto, menu);
        _menuRepository.Update(menu);
        await _menuRepository.SaveChangesAsync();
        await BumpAllUsersTokenVersionAsync();
    }

    /// <summary>
    /// 删除菜单：存在子菜单时禁止删除，删除后递增所有用户的 TokenVersion 以刷新权限。
    /// </summary>
    /// <param name="id">要删除的菜单ID。</param>
    /// <exception cref="NotFoundException">指定ID的菜单不存在时抛出。</exception>
    /// <exception cref="BadRequestException">该菜单下仍存在子菜单时抛出。</exception>
    public async Task DeleteMenuAsync(int id)
    {
        _logger.LogInformation("Deleting menu: {Id}", id);
        var menu = await _menuRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(MenuEntity), id);
        var allMenus = await _menuRepository.GetAllAsync();
        if (allMenus.Any(m => m.ParentId == id))
        {
            throw new BadRequestException("请先删除该菜单下的子菜单");
        }

        _menuRepository.Delete(menu);
        await _menuRepository.SaveChangesAsync();
        await BumpAllUsersTokenVersionAsync();
    }

    /// <summary>
    /// 以批量更新的方式递增所有用户的 TokenVersion，使现有登录令牌失效并触发权限重新加载。
    /// </summary>
    /// <returns>表示异步更新操作的任务。</returns>
    private async Task BumpAllUsersTokenVersionAsync()
    {
        await _unitOfWork.DbContext.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(user => user.TokenVersion, user => user.TokenVersion + 1));
    }

    /// <summary>
    /// 根据父级ID递归构建菜单树，同级节点按排序值升序排列。
    /// </summary>
    /// <param name="allMenus">全部菜单节点集合。</param>
    /// <param name="parentId">当前层级的父级菜单ID，根节点为 0。</param>
    /// <returns>指定父级下的菜单树节点集合。</returns>
    private static IEnumerable<MenuTreeDto> BuildMenuTree(List<MenuTreeDto> allMenus, int parentId)
    {
        return allMenus
            .Where(m => m.ParentId == parentId)
            .OrderBy(m => m.Sort)
            .Select(m =>
            {
                m.Children = BuildMenuTree(allMenus, m.Id).ToList();
                return m;
            })
            .ToList();
    }
}
