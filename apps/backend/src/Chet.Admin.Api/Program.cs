// <copyright file="Program.cs" company="Chet.Admin">
// Copyright (c) Chet.Admin. All rights reserved.
// </copyright>

using Chet.Admin.Api.Authorization;
using Chet.Admin.Api.Configurations;
using Chet.Admin.Api.Filters;
using Chet.Admin.Api.Middleware;
using Chet.Admin.Application;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Infrastructure;
using Chet.Admin.Api.Converters;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Serilog;

/*
 * ASP.NET Core Web API 应用程序入口点
 *
 * 架构概览：
 *   - Api（表示层）：控制器、中间件、过滤器、HTTP 配置与组合根
 *   - Application（应用层）：用例服务、契约、DTO、验证器与映射，通过 IApplicationDbContext 访问持久化
 *   - Domain（领域层）：领域实体
 *   - Infrastructure（基础设施层）：EF Core、仓储、缓存、日志
 *   - Worker（后台任务）：定时任务宿主
 *
 * 技术栈：.NET 10、EF Core 10 (SQLite)、Redis（可选，NoOp 降级）、JWT、Mapster、FluentValidation、Serilog、Swagger。
 */

// ============================================
// 第一阶段：初始化和前置检查
// ============================================

Log.Information("Starting application...");

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureSerilog();


var appSettings = builder.Configuration.GetSection("AppSettings").Get<AppSettings>()
    ?? throw new InvalidOperationException("The AppSettings configuration section is required.");

const string developmentJwtSecret = "YourSecretKeyForJWTAuthentication1234567890";
if (builder.Environment.IsProduction() && appSettings.Jwt?.SecretKey == developmentJwtSecret)
{
    throw new InvalidOperationException("AppSettings:Jwt:SecretKey must be provided via environment/configuration in Production.");
}
builder.Services.AddSingleton(appSettings);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, PermissionAuthorizationHandler>();

var dataDirectory = Path.Combine(Directory.GetCurrentDirectory(), "data");
Directory.CreateDirectory(dataDirectory);

var keyRingPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(dataDirectory, "keys");
Directory.CreateDirectory(keyRingPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath))
    .SetApplicationName("Chet.Admin");

// ============================================
// 第二阶段：服务注册（依赖注入配置）
// ============================================

builder.Services.AddControllers(options =>
{
    options.Filters.Add<ApiExceptionFilter>();
    options.Filters.Add<ValidationFilter>();
})
.AddJsonOptions(options =>
{
    // SQLite 存储的 DateTime 读回时 Kind=Unspecified，System.Text.Json 默认序列化时不带 Z 后缀
    // 这里统一指定 Kind=Utc，使输出带 Z，前端 new Date() 可正确按 UTC 解析并转本地时区显示
    options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
});

builder.Services.ConfigureApiVersioning();

builder.Services.ConfigureSwagger();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, appSettings!);

builder.Services.ConfigureFluentValidation();

builder.Services.ConfigureJwt(appSettings!);

builder.Services.ConfigureCors(builder.Configuration);

// ============================================
// 第三阶段：构建应用实例
// ============================================

var app = builder.Build();

// ============================================
// 第四阶段：数据库初始化
// ============================================

var seedEnabled = !builder.Environment.IsProduction() || builder.Configuration.GetValue("Seed:Enabled", false);
await app.Services.InitializeDatabaseAsync(seedEnabled);

// ============================================
// 第五阶段：中间件管道配置
// ============================================

app.ConfigureExceptionHandling();

// 添加日志上下文中间件，为所有请求添加上下文信息
app.UseLogContext();

app.UseCors("DefaultPolicy");

app.UseRateLimiting();

if (!app.Environment.IsDevelopment() && builder.Configuration.GetValue("HttpsRedirection:Enabled", false))
{
    app.UseHttpsRedirection();
}

app.ConfigureSwaggerUI();

app.ConfigureAuthMiddleware(appSettings!);

// 添加操作日志中间件，记录API写操作
app.UseMiddleware<AuditLogMiddleware>();

// 添加在线用户追踪中间件，刷新用户活跃时间
app.UseMiddleware<OnlineUserTrackingMiddleware>();

var uploadsDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), appSettings.Storage?.UploadsPath ?? "data/uploads"));
if (!Directory.Exists(uploadsDir))
{
    Directory.CreateDirectory(uploadsDir);
}
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsDir),
    RequestPath = "/uploads",
    OnPrepareResponse = ctx => ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff"
});

app.MapControllers();

if (app.Environment.IsDevelopment())
{
    app.MapGet("/", () => Results.Redirect("/swagger"));
}

// ============================================
// 第六阶段：启动应用
// ============================================

app.Lifetime.ApplicationStarted.Register(() =>
{
    var server = app.Services.GetRequiredService<IServer>();
    var addresses = server.Features
        .Get<IServerAddressesFeature>()?
        .Addresses
        .OrderBy(address => address, StringComparer.OrdinalIgnoreCase)
        .ToArray()
        ?? [];

    Log.Information(
        "Application started successfully. Listening on {Urls}",
        addresses.Length > 0 ? addresses : ["<address unavailable>"]);
});

app.Run();

public partial class Program
{
}
