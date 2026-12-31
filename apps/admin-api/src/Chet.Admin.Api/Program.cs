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
 * ASP.NET Core Web API 应用程序入口点（组合根）
 *
 * 启动流程：
 *   1. 加载并校验应用配置（AppSettings、生产环境 JWT 密钥、数据保护密钥环）
 *   2. 注册依赖注入服务（控制器与过滤器、API 版本、Swagger、应用与基础设施层、认证、CORS）
 *   3. 构建应用实例并初始化数据库（迁移与可选种子数据）
 *   4. 编排 HTTP 请求管道（异常处理、日志上下文、限流、认证、审计、在线用户追踪、静态文件）
 *   5. 启动主机并输出监听地址
 *
 * 分层结构：
 *   Api             表示层：控制器、中间件、过滤器、HTTP 配置与组合根
 *   Application     应用层：用例服务、契约、DTO、验证器与对象映射
 *   Domain          领域层：领域实体
 *   Infrastructure  基础设施层：EF Core、仓储、缓存、日志
 *   Worker          后台任务：定时任务宿主
 *
 * 技术栈：.NET 10、EF Core 10（SQLite）、Redis（可选，NoOp 降级）、JWT、Mapster、FluentValidation、Serilog、Swagger
 */

// ============================================================================
// 1. 应用引导与配置校验
// ============================================================================

Log.Information("Starting application...");

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureSerilog();

// 绑定强类型配置，AppSettings 缺失时立即终止启动
var appSettings = builder.Configuration.GetSection("AppSettings").Get<AppSettings>()
    ?? throw new InvalidOperationException("The AppSettings configuration section is required.");

// 生产环境禁止沿用开发默认密钥，防止令牌可被伪造
const string developmentJwtSecret = "YourSecretKeyForJWTAuthentication1234567890";
if (builder.Environment.IsProduction() && appSettings.Jwt?.SecretKey == developmentJwtSecret)
{
    throw new InvalidOperationException("AppSettings:Jwt:SecretKey must be provided via environment/configuration in Production.");
}

// 基础服务：强类型配置、当前请求用户访问器与基于权限策略的授权组件
builder.Services.AddSingleton(appSettings);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, PermissionAuthorizationHandler>();

// 数据保护：密钥环持久化到磁盘，确保应用重启后受保护数据仍可解密
var dataDirectory = Path.Combine(Directory.GetCurrentDirectory(), "data");
Directory.CreateDirectory(dataDirectory);

var keyRingPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(dataDirectory, "keys");
Directory.CreateDirectory(keyRingPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath))
    .SetApplicationName("Chet.Admin");

// ============================================================================
// 2. 依赖注入与服务注册
// ============================================================================

// 控制器与全局过滤器（未处理异常转换、请求模型验证）
builder.Services.AddControllers(options =>
{
    options.Filters.Add<ApiExceptionFilter>();
    options.Filters.Add<ValidationFilter>();
})
.AddJsonOptions(options =>
{
    // SQLite 读回的 DateTime 其 Kind 为 Unspecified，默认序列化不带 Z 后缀；
    // 统一按 UTC 输出带 Z 的 ISO 8601 格式，前端可正确解析并转换到本地时区
    options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
});

// API 版本与 OpenAPI 文档
builder.Services.ConfigureApiVersioning();

builder.Services.ConfigureSwagger();

// 应用层与基础设施层（业务服务、EF Core、Redis、日志等）
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, appSettings!);

// 请求验证、JWT 认证与跨域策略
builder.Services.ConfigureFluentValidation();

builder.Services.ConfigureJwt(appSettings!);

builder.Services.ConfigureCors(builder.Configuration);

// ============================================================================
// 3. 构建应用实例与数据库初始化
// ============================================================================

var app = builder.Build();

// 生产环境默认关闭种子数据，可通过 Seed:Enabled 显式开启
var seedEnabled = !builder.Environment.IsProduction() || builder.Configuration.GetValue("Seed:Enabled", false);
await app.Services.InitializeDatabaseAsync(seedEnabled);

// ============================================================================
// 4. HTTP 请求管道编排
// ============================================================================

// 中间件按注册顺序依次执行，顺序直接影响异常处理与认证行为，调整时需谨慎

// 全局异常处理：将未捕获异常转换为统一 API 响应
app.ConfigureExceptionHandling();

// 日志上下文：为当前请求注入追踪标识与用户上下文信息
app.UseLogContext();

// 跨域策略（策略名 DefaultPolicy）
app.UseCors("DefaultPolicy");

// 基于客户端标识的请求限流
app.UseRateLimiting();

// 非开发环境按配置启用 HTTPS 重定向
if (!app.Environment.IsDevelopment() && builder.Configuration.GetValue("HttpsRedirection:Enabled", false))
{
    app.UseHttpsRedirection();
}

// Swagger UI（仅非生产环境或按配置开放）
app.ConfigureSwaggerUI();

// JWT 认证与授权管道，并在启用 JWT 时挂载强制修改密码拦截中间件
app.ConfigureAuthMiddleware(appSettings!);

// 审计日志：记录 API 写操作并对敏感字段脱敏
app.UseMiddleware<AuditLogMiddleware>();

// 在线用户追踪：刷新当前用户的在线活跃时间
app.UseMiddleware<OnlineUserTrackingMiddleware>();

// 静态文件：将上传目录映射至 /uploads，并附加 nosniff 安全响应头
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

// 路由映射；开发环境访问根路径时重定向至 Swagger
app.MapControllers();

if (app.Environment.IsDevelopment())
{
    app.MapGet("/", () => Results.Redirect("/swagger"));
}

// ============================================================================
// 5. 启动主机并输出监听地址
// ============================================================================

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

/// <summary>
/// 应用程序入口类型，作为 Web 应用集成测试定位顶层语句入口点的占位公开类型。
/// </summary>
public partial class Program
{
}
