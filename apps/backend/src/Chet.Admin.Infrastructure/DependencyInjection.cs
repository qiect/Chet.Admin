using Chet.Admin.Infrastructure.Caching;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Contracts;
using Chet.Admin.Application.Runtime.Abstractions;
using Chet.Admin.Application.Runtime.Contracts;
using Chet.Admin.Application.Contracts.Cache;
using Chet.Admin.Application.Modules.Organization.Contracts.Department;
using Chet.Admin.Application.Modules.SystemSettings.Contracts.Dictionary;
using Chet.Admin.Application.Modules.Authorization.Contracts.Menu;
using Chet.Admin.Application.Modules.Authorization.Contracts.Role;
using Chet.Admin.Application.Modules.Identity.Contracts.User;
using Chet.Admin.Infrastructure.Persistence;
using Chet.Admin.Infrastructure.Persistence.Department;
using Chet.Admin.Infrastructure.Persistence.Dictionary;
using Chet.Admin.Infrastructure.Persistence.Menu;
using Chet.Admin.Infrastructure.Persistence.Role;
using Chet.Admin.Infrastructure.Persistence.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Chet.Admin.Infrastructure;

public static class DependencyInjection
{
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

        services.AddScoped<IAdminDbContext>(provider =>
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
