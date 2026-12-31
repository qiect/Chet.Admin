using System.Runtime.ExceptionServices;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chet.Admin.Application.Modules.Audit.Contracts;
using Chet.Admin.Application.Modules.Audit.Dtos;

namespace Chet.Admin.Api.Middleware;

public class AuditLogMiddleware
{
    private static readonly string[] SensitiveKeys =
    {
        "password", "token", "secret", "captcha", "apikey", "api_key", "authorization",
    };

    private static readonly Dictionary<string, string> ModuleMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "users", "User" },
        { "roles", "Role" },
        { "menus", "Menu" },
        { "departments", "Department" },
        { "dictionaries", "Dictionary" },
        { "auth", "Auth" },
        { "auditlogs", "AuditLog" },
        { "files", "File" },
        { "notifications", "Notification" },
        { "dashboard", "Dashboard" },
        { "onlineusers", "OnlineUser" },
    };

    private static readonly Dictionary<string, string> ModuleLabelMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "User", "用户管理" },
        { "Role", "角色管理" },
        { "Menu", "菜单管理" },
        { "Department", "部门管理" },
        { "Dictionary", "字典管理" },
        { "Auth", "认证授权" },
        { "AuditLog", "审计日志" },
        { "File", "文件管理" },
        { "Notification", "通知管理" },
        { "Dashboard", "仪表盘" },
        { "OnlineUser", "在线用户" },
    };

    private static readonly Dictionary<string, string> ActionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "POST", "Create" },
        { "PUT", "Update" },
        { "PATCH", "Update" },
        { "DELETE", "Delete" },
    };

    private static readonly Dictionary<string, string> ActionLabelMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "Create", "新增" },
        { "Update", "修改" },
        { "Delete", "删除" },
        { "Login", "登录" },
        { "Logout", "退出登录" },
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<AuditLogMiddleware> _logger;

    public AuditLogMiddleware(RequestDelegate next, ILogger<AuditLogMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        var path = context.Request.Path.Value ?? "";

        if (!path.StartsWith("/api/v") || context.Request.Method == "GET")
        {
            await _next(context);
            return;
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        string? requestData = null;
        if (context.Request.Body.CanSeek)
        {
            context.Request.Body.Position = 0;
            using var reader = new StreamReader(context.Request.Body, leaveOpen: true);
            requestData = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;
            requestData = RedactRequestBody(requestData);
        }

        var originalBodyStream = context.Response.Body;
        using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;
        Exception? unhandledException = null;

        try
        {
            await _next(context);
            responseBody.Position = 0;
            await responseBody.CopyToAsync(originalBodyStream);
        }
        catch (Exception ex)
        {
            unhandledException = ex;
        }
        finally
        {
            context.Response.Body = originalBodyStream;
        }

        stopwatch.Stop();

        if (context.User.FindFirst(ClaimTypes.NameIdentifier) is { } userIdClaim
            && int.TryParse(userIdClaim.Value, out var userId))
        {
            var userName = context.User.FindFirst(ClaimTypes.Name)?.Value ?? $"用户{userId}";
            var httpMethod = context.Request.Method;
            var statusCode = unhandledException != null ? StatusCodes.Status500InternalServerError : context.Response.StatusCode;
            var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "";
            var userAgent = context.Request.Headers.UserAgent.ToString();

            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var controllerName = segments.Length >= 3 ? segments[2] : "";
            var module = ModuleMap.TryGetValue(controllerName, out var m) ? m : controllerName;

            var action = ActionMap.TryGetValue(httpMethod, out var a) ? a : httpMethod;
            var lastSegment = segments.Length > 0 ? segments[^1].ToLowerInvariant() : "";
            if (controllerName.Equals("auth", StringComparison.OrdinalIgnoreCase))
            {
                action = lastSegment switch
                {
                    "login" => "Login",
                    "logout" => "Logout",
                    _ => action,
                };
            }

            var moduleLabel = ModuleLabelMap.TryGetValue(module, out var ml) ? ml : module;
            var actionLabel = ActionLabelMap.TryGetValue(action, out var al) ? al : action;

            if (requestData != null && requestData.Length > 2000)
                requestData = requestData[..2000] + "...(truncated)";

            var auditLog = new AuditLogDto
            {
                UserId = userId,
                UserName = userName,
                Action = action,
                Module = module,
                Description = $"{moduleLabel} - {actionLabel}",
                HttpMethod = httpMethod,
                RequestPath = path,
                RequestData = requestData,
                StatusCode = statusCode,
                ClientIp = clientIp,
                UserAgent = userAgent,
                Duration = stopwatch.ElapsedMilliseconds,
                OperatedAt = DateTime.UtcNow,
            };

            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var auditLogService = scope.ServiceProvider.GetRequiredService<IAuditLogService>();
                    await auditLogService.LogAsync(auditLog);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to write audit log for {Method} {Path}", auditLog.HttpMethod, auditLog.RequestPath);
                }
            });
        }

        if (unhandledException != null)
        {
            ExceptionDispatchInfo.Capture(unhandledException).Throw();
        }
    }

    private static string RedactRequestBody(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return raw;
        }

        try
        {
            var node = JsonNode.Parse(raw);
            RedactNode(node);
            return node?.ToJsonString() ?? "***";
        }
        catch (JsonException)
        {
            return "[non-json body omitted]";
        }
    }

    private static void RedactNode(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (var key in jsonObject.Select(pair => pair.Key).ToList())
                {
                    if (SensitiveKeys.Any(sensitive => key.Contains(sensitive, StringComparison.OrdinalIgnoreCase)))
                    {
                        jsonObject[key] = "***";
                    }
                    else
                    {
                        RedactNode(jsonObject[key]);
                    }
                }
                break;
            case JsonArray jsonArray:
                foreach (var item in jsonArray)
                {
                    RedactNode(item);
                }
                break;
        }
    }
}
