using Chet.Admin.Application.Abstractions;
using Chet.Admin.Domain.Identity;

namespace Chet.Admin.Application.Modules.Authorization.Contracts
{
    /// <summary>
    /// 菜单仓储接口
    /// </summary>
    public interface IMenuRepository : IRepository<MenuEntity>
    {
        /// <summary>
        /// 根据角色ID获取菜单列表
        /// </summary>
        /// <param name="roleId">角色ID</param>
        /// <returns>菜单实体集合</returns>
        Task<IEnumerable<MenuEntity>> GetMenusByRoleIdAsync(int roleId);

        /// <summary>
        /// 根据用户ID获取菜单列表
        /// </summary>
        /// <param name="userId">用户ID</param>
        /// <returns>菜单实体集合</returns>
        Task<IEnumerable<MenuEntity>> GetMenusByUserIdAsync(int userId);

        /// <summary>
        /// 根据父级ID获取子菜单列表
        /// </summary>
        /// <param name="parentId">父级菜单ID</param>
        /// <returns>菜单实体集合</returns>
        Task<IEnumerable<MenuEntity>> GetMenusByParentIdAsync(int parentId);

        /// <summary>
        /// 根据用户ID查询其所有权限码（从菜单表的Button/Api节点获取）
        /// </summary>
        /// <param name="userId">用户ID</param>
        /// <returns>权限码字符串列表</returns>
        Task<List<string>> GetPermissionCodesByUserIdAsync(int userId);
    }
}
