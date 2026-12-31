using Chet.Admin.Domain.Audit;
using Chet.Admin.Domain.Department;
using Chet.Admin.Domain.Dictionary;
using Chet.Admin.Domain.File;
using Chet.Admin.Domain.Menu;
using Chet.Admin.Domain.Notification;
using Chet.Admin.Domain.Role;
using Chet.Admin.Domain.User;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Application.Runtime.Abstractions;

/// <summary>
/// Application 层使用的数据访问端口。
/// 具体的 EF Core DbContext 由 Infrastructure 实现。
/// </summary>
public interface IAdminDbContext
{
    DbSet<UserEntity> Users { get; }
    DbSet<RoleEntity> Roles { get; }
    DbSet<UserRoleEntity> UserRoles { get; }
    DbSet<MenuEntity> Menus { get; }
    DbSet<RoleMenuEntity> RoleMenus { get; }
    DbSet<RoleDataScopeDeptEntity> RoleDataScopeDepts { get; }
    DbSet<DepartmentEntity> Departments { get; }
    DbSet<DictionaryEntity> Dictionaries { get; }
    DbSet<AuditLogEntity> AuditLogs { get; }
    DbSet<NotificationEntity> Notifications { get; }
    DbSet<NotificationRecipientEntity> NotificationRecipients { get; }
    DbSet<FileEntity> Files { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
