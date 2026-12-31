using System.Collections.Concurrent;
using System.Net;
using Chet.Admin.Api.Responses;

namespace Chet.Admin.Api.Middleware;

public class RateLimitingMiddleware
{
    private static readonly ConcurrentDictionary<string, (int Count, DateTime WindowStart)> RequestLog = new();
    private static readonly Timer CleanupTimer = new(CleanupExpiredRecords, null, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5));

    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;
    private readonly bool _enabled;
    private readonly int _loginLimit;
    private readonly int _captchaLimit;
    private readonly HashSet<string> _trustedProxies;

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

    private static void CleanupExpiredRecords(object? state)
    {
        var cutoffTime = DateTime.UtcNow.AddMinutes(-5);
        foreach (var key in RequestLog.Keys.Where(k => RequestLog.TryGetValue(k, out var record) && record.WindowStart < cutoffTime).ToList())
        {
            RequestLog.TryRemove(key, out _);
        }
    }
}

public static class RateLimitingMiddlewareExtensions
{
    public static IApplicationBuilder UseRateLimiting(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<RateLimitingMiddleware>();
    }
}
