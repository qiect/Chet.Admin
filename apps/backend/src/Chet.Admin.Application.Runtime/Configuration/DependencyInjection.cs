using Chet.Admin.Application.Contracts;
using Chet.Admin.Application.Runtime.Abstractions;
using Chet.Admin.Application.Runtime.Contracts;
using Chet.Admin.Application.Modules.Audit.Contracts.Audit;
using Chet.Admin.Application.Modules.Identity.Contracts.Auth;
using Chet.Admin.Application.Modules.SystemSettings.Contracts.Dashboard;
using Chet.Admin.Application.Modules.Organization.Contracts.Department;
using Chet.Admin.Application.Modules.SystemSettings.Contracts.Dictionary;
using Chet.Admin.Application.Modules.Files.Contracts.File;
using Chet.Admin.Application.Modules.Identity.Contracts.Jwt;
using Chet.Admin.Application.Modules.Authorization.Contracts.Menu;
using Chet.Admin.Application.Modules.SystemSettings.Contracts.Notification;
using Chet.Admin.Application.Modules.Authorization.Contracts.Role;
using Chet.Admin.Application.Modules.Identity.Contracts.Security;
using Chet.Admin.Application.Modules.Identity.Contracts.User;
using Chet.Admin.Application.Mappings;
using Chet.Admin.Application.Runtime.Modules.Audit.Services.Audit;
using Chet.Admin.Application.Runtime.Modules.Identity.Services.Auth;
using Chet.Admin.Application.Runtime.Modules.SystemSettings.Services.Dashboard;
using Chet.Admin.Application.Runtime.Modules.Organization.Services.Department;
using Chet.Admin.Application.Runtime.Modules.SystemSettings.Services.Dictionary;
using Chet.Admin.Application.Runtime.Modules.Files.Services.File;
using Chet.Admin.Application.Runtime.Modules.Identity.Services.Jwt;
using Chet.Admin.Application.Runtime.Modules.Authorization.Services.Menu;
using Chet.Admin.Application.Runtime.Modules.SystemSettings.Services.Notification;
using Chet.Admin.Application.Runtime.Modules.Authorization.Services.Role;
using Chet.Admin.Application.Runtime.Modules.Identity.Services.Security;
using Chet.Admin.Application.Runtime.Modules.Identity.Services.User;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IMapper, ReflectionMapper>();
        services.AddMemoryCache();

        services.AddScoped<IPasswordService, PasswordService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IDataScopeService, DataScopeService>();
        services.AddScoped<IMenuService, MenuService>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IDictionaryService, DictionaryService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IFileService, FileService>();
        services.AddSingleton<IOnlineUserService, OnlineUserService>();
        services.AddSingleton<CaptchaService>();

        return services;
    }
}
