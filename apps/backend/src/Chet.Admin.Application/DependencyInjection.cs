using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Mappings;
using Chet.Admin.Application.Modules.Audit.Contracts;
using Chet.Admin.Application.Modules.Audit.Services;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Authorization.Services;
using Chet.Admin.Application.Modules.Files.Contracts;
using Chet.Admin.Application.Modules.Files.Services;
using Chet.Admin.Application.Modules.Identity.Contracts;
using Chet.Admin.Application.Modules.Identity.Services;
using Chet.Admin.Application.Modules.Organization.Contracts;
using Chet.Admin.Application.Modules.Organization.Services;
using Chet.Admin.Application.Modules.SystemSettings.Contracts;
using Chet.Admin.Application.Modules.SystemSettings.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Application;

/// <summary>
/// 应用层依赖注入扩展，集中注册映射配置、验证器、缓存及应用服务实现。
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// 向服务容器注册应用层依赖。服务实现按生命周期注册：映射器、在线用户服务与验证码服务为单例，其余业务服务为作用域服务。
    /// </summary>
    /// <param name="services">待扩展的服务集合</param>
    /// <returns>注入完成后的服务集合，便于链式调用</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(MappingConfiguration.Create());
        services.AddSingleton<IMapper, MapsterObjectMapper>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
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
