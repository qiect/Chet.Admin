using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Authorization.Services;

public class MenuService : IMenuService
{
    private readonly IMenuRepository _menuRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ILogger<MenuService> _logger;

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

    public async Task<MenuDto> GetMenuByIdAsync(int id)
    {
        _logger.LogInformation("Getting menu by id: {Id}", id);
        var menu = await _menuRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(MenuEntity), id);
        return _mapper.Map<MenuDto>(menu);
    }

    public async Task<IEnumerable<MenuDto>> GetAllMenusAsync()
    {
        _logger.LogInformation("Getting all menus");
        var menus = await _menuRepository.GetAllAsync();
        return _mapper.Map<IEnumerable<MenuDto>>(menus);
    }

    public async Task<IEnumerable<MenuTreeDto>> GetMenuTreeAsync()
    {
        _logger.LogInformation("Getting menu tree");
        var menus = await _menuRepository.GetAllAsync();
        var menuDtos = _mapper.Map<List<MenuTreeDto>>(menus);
        return BuildMenuTree(menuDtos, 0);
    }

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

    private async Task BumpAllUsersTokenVersionAsync()
    {
        await _unitOfWork.DbContext.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(user => user.TokenVersion, user => user.TokenVersion + 1));
    }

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
