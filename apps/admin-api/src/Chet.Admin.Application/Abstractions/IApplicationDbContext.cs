using Chet.Admin.Domain.Audit;
using Chet.Admin.Domain.Organization;
using Chet.Admin.Domain.SystemSettings;
using Chet.Admin.Domain.Files;
using Chet.Admin.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Application.Abstractions;

/// <summary>
/// Application 层使用的数据访问端口。
/// 具体的 EF Core DbContext 由 Infrastructure 实现。
/// </summary>
public interface IApplicationDbContext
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
