using System.Collections.Concurrent;
using System.Net;
using Chet.Admin.Api.Responses;

namespace Chet.Admin.Api.Middleware;

/// <summary>
/// 限流中间件：基于内存计数对登录与验证码接口按客户端 IP 限制请求频率。
/// </summary>
/// <remarks>
/// 限流配置来自 <c>RateLimiting</c> 配置节（<c>Enabled</c>、<c>LoginPerMinute</c>、<c>CaptchaPerMinute</c>、<c>TrustedProxies</c>）。
/// 只有请求路径包含 <c>/login</c> 或 <c>/captcha</c> 时才参与限流，其余请求直接放行。
/// 计数按「客户端 IP + 路径」在 1 分钟窗口内累计，超出阈值时返回 429 并附带 <c>Retry-After</c> 响应头。
/// </remarks>
public class RateLimitingMiddleware
{
    /// <summary>
    /// 请求计数记录表，键为「客户端 IP:请求路径」，值为当前窗口的计数与窗口起始时间。
    /// </summary>
    private static readonly ConcurrentDictionary<string, (int Count, DateTime WindowStart)> RequestLog = new();

    /// <summary>
    /// 过期记录清理定时器，每 5 分钟触发一次清理。
    /// </summary>
    private static readonly Timer CleanupTimer = new(CleanupExpiredRecords, null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));

    /// <summary>
    /// 请求管道中的下一个中间件委托。
    /// </summary>
    private readonly RequestDelegate _next;

    /// <summary>
    /// 日志记录器，用于记录触发限流的客户端信息。
    /// </summary>
    private readonly ILogger<RateLimitingMiddleware> _logger;

    /// <summary>
    /// 是否启用限流；关闭时中间件直接放行所有请求。
    /// </summary>
    private readonly bool _enabled;

    /// <summary>
    /// 登录接口每分钟允许的最大请求次数。
    /// </summary>
    private readonly int _loginLimit;

    /// <summary>
    /// 验证码接口每分钟允许的最大请求次数。
    /// </summary>
    private readonly int _captchaLimit;

    /// <summary>
    /// 受信任代理的 IP 集合；仅当直连地址命中该集合时才采信转发头中的客户端 IP。
    /// </summary>
    private readonly HashSet<string> _trustedProxies;

    /// <summary>
    /// 初始化限流中间件并从配置读取限流参数。
    /// </summary>
    /// <param name="next">请求管道中的下一个中间件委托。</param>
    /// <param name="logger">日志记录器。</param>
    /// <param name="configuration">应用配置，用于读取 <c>RateLimiting</c> 配置节。</param>
    public RateLimitingMiddleware(
        RequestDelegate next,
        ILogger<RateLimitingMiddleware> logger,
        IConfiguration configuration)
    {
        _next = next;
        _logger = logger;
        _enabled = configuration.GetValue("RateLimiting:Enabled", true);
        _loginLimit = Math.Max(1, configuration.GetValue("RateLimiting:LoginPerMinute", 5));
        _captchaLimit = Math.Max(1, configuration.GetValue("RateLimiting:CaptchaPerMinute", 30));
        _trustedProxies = (configuration.GetSection("RateLimiting:TrustedProxies").Get<string[]>() ?? [])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 处理 HTTP 请求：对登录与验证码接口按客户端 IP 进行限流，超限时直接返回 429 响应。
    /// </summary>
    /// <param name="context">当前 HTTP 请求上下文。</param>
    /// <returns>表示异步处理过程的任务。</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        if (!_enabled)
        {
            await _next(context);
            return;
        }

        var path = context.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;
        int? limit = path.Contains("/login") ? _loginLimit
            : path.Contains("/captcha") ? _captchaLimit
            : null;
        if (limit is null)
        {
            await _next(context);
            return;
        }

        var clientIp = GetClientIpAddress(context, _trustedProxies);
        var key = $"{clientIp}:{path}";
        var now = DateTime.UtcNow;

        var record = RequestLog.AddOrUpdate(key,
            addValue: (1, now),
            updateValueFactory: (_, existing) =>
                (now - existing.WindowStart).TotalMinutes < 1
                    ? (existing.Count + 1, existing.WindowStart)
                    : (1, now));

        if (record.Count > limit.Value)
        {
            _logger.LogWarning(
                "Rate limit exceeded for {ClientIp} on {Path}. Count: {Count}, Max: {Max}",
                clientIp, path, record.Count, limit.Value);
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = Math.Max(1, 60 - (int)(now - record.WindowStart).TotalSeconds).ToString();
            await context.Response.WriteAsJsonAsync(ApiResponse.Error("请求过于频繁，请稍后再试", 429));
            return;
        }

        await _next(context);
    }

    /// <summary>
    /// 解析客户端真实 IP：将 IPv4 映射地址归一化为 IPv4；仅当直连地址为受信任代理时，
    /// 才优先取 <c>X-Forwarded-For</c> 的首个地址或 <c>X-Real-Ip</c>，否则使用连接远程地址。
    /// </summary>
    /// <param name="context">当前 HTTP 请求上下文。</param>
    /// <param name="trustedProxies">受信任代理的 IP 集合。</param>
    /// <returns>客户端 IP 字符串；无法获取时返回 <c>unknown</c>。</returns>
    private static string GetClientIpAddress(HttpContext context, HashSet<string> trustedProxies)
    {
        var remoteIp = context.Connection.RemoteIpAddress;
        if (remoteIp != null && remoteIp.IsIPv4MappedToIPv6)
        {
            remoteIp = remoteIp.MapToIPv4();
        }

        // 仅当直连地址是受信任代理时才采信转发头，避免客户端伪造 X-Forwarded-For 绕过限流
        if (remoteIp != null && trustedProxies.Contains(remoteIp.ToString()))
        {
            var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                return forwardedFor.Split(',')[0].Trim();
            }

            var realIp = context.Request.Headers["X-Real-Ip"].FirstOrDefault();
            if (!string.IsNullOrEmpty(realIp))
            {
                return realIp.Trim();
            }
        }

        return remoteIp?.ToString() ?? "unknown";
    }

    /// <summary>
    /// 定时清理计数表，移除窗口起始时间早于 5 分钟前的过期记录，避免内存持续增长。
    /// </summary>
    /// <param name="state">定时器回调状态参数，此处未使用。</param>
    private static void CleanupExpiredRecords(object? state)
    {
        var cutoffTime = DateTime.UtcNow.AddMinutes(-5);
        foreach (var key in RequestLog.Keys.Where(k => RequestLog.TryGetValue(k, out var record) && record.WindowStart < cutoffTime).ToList())
        {
            RequestLog.TryRemove(key, out _);
        }
    }
}

/// <summary>
/// 限流中间件注册扩展方法。
/// </summary>
public static class RateLimitingMiddlewareExtensions
{
    /// <summary>
    /// 将限流中间件注册到请求管道。
    /// </summary>
    /// <param name="builder">应用程序构建器。</param>
    /// <returns>传入的应用程序构建器，便于链式调用。</returns>
    public static IApplicationBuilder UseRateLimiting(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<RateLimitingMiddleware>();
    }
}
