using Chet.Admin.Infrastructure.Caching;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Organization.Contracts;
using Chet.Admin.Application.Modules.SystemSettings.Contracts;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Identity.Contracts;
using Chet.Admin.Infrastructure.Persistence;
using Chet.Admin.Infrastructure.Persistence.Organization;
using Chet.Admin.Infrastructure.Persistence.SystemSettings;
using Chet.Admin.Infrastructure.Persistence.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Chet.Admin.Infrastructure;

/// <summary>
/// 基础设施层依赖注入扩展
/// </summary>
/// <remarks>
/// 统一注册持久化（EF Core 与仓储/工作单元）、缓存（Redis 或空实现）等基础设施服务。
/// 缓存实现根据 <c>AppSettings.Redis.Enabled</c> 在 Redis 与空操作实现之间切换。
/// </remarks>
public static class DependencyInjection
{
    /// <summary>
    /// 向服务容器注册基础设施层组件
    /// </summary>
    /// <remarks>
    /// 注册内容包括：基于 SQLite 的 <c>AppDbContext</c>、<c>IApplicationDbContext</c>、<c>IUnitOfWork</c>、
    /// 泛型仓储及各模块专用仓储；当配置启用 Redis 时注册 <c>RedisCacheService</c> 与单例连接复用器，
    /// 否则回退为空操作的 <c>NoOpCacheService</c>。Redis 连接设置 AbortOnConnectFail 为 false，避免启动期因缓存不可用而失败。
    /// </remarks>
    /// <param name="services">待扩展的服务集合</param>
    /// <param name="configuration">应用配置，用于读取数据库连接字符串</param>
    /// <param name="appSettings">应用设置，用于判定是否启用 Redis 并获取其连接字符串</param>
    /// <returns>注册完成后的服务集合，便于链式调用</returns>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        AppSettings appSettings)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(
                configuration.GetConnectionString("DefaultConnection"),
                sqlOptions =>
                {
                    sqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                    sqlOptions.CommandTimeout(30);
                }));

        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<AppDbContext>());

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped(typeof(IRepository<>), typeof(EfCoreRepository<>));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IMenuRepository, MenuRepository>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<IDictionaryRepository, DictionaryRepository>();

        if (appSettings.Redis?.Enabled == true)
        {
            services.AddScoped<ICacheService, RedisCacheService>();

            var connectionString = appSettings.Redis.ConnectionString ?? "localhost:6379";
            var options = ConfigurationOptions.Parse(connectionString);
            options.AbortOnConnectFail = false;
            services.AddSingleton<IConnectionMultiplexer>(
                ConnectionMultiplexer.Connect(options));
        }
        else
        {
            services.AddScoped<ICacheService, NoOpCacheService>();
        }

        return services;
    }
}
