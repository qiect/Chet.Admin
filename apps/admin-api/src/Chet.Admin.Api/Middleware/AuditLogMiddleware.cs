using System.Runtime.ExceptionServices;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chet.Admin.Application.Modules.Audit.Contracts;
using Chet.Admin.Application.Modules.Audit.Dtos;

namespace Chet.Admin.Api.Middleware;

/// <summary>
/// 操作审计日志中间件：记录 <c>/api/v</c> 下的写操作（非 GET 请求），并在请求完成后异步落库。
/// </summary>
/// <remarks>
/// 仅当请求已认证（存在用户标识声明）时记录；请求体会先进行敏感字段脱敏并截断至 2000 字符。
/// 审计写入失败仅记录错误日志，不影响主请求结果；未处理异常会在记录后原样重新抛出。
/// </remarks>
public class AuditLogMiddleware
{
    /// <summary>
    /// 敏感字段关键字集合，字段名包含其中任意关键字（忽略大小写）时其值会被替换为掩码。
    /// </summary>
    private static readonly string[] SensitiveKeys =
    {
        "password", "token", "secret", "captcha", "apikey", "api_key", "authorization",
    };

    /// <summary>
    /// 路由控制器名到审计模块标识的映射，未命中时直接使用控制器名作为模块标识。
    /// </summary>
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

    /// <summary>
    /// 审计模块标识到中文显示名称的映射，用于拼装审计描述。
    /// </summary>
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

    /// <summary>
    /// HTTP 方法到审计操作类型的映射，未命中时直接使用 HTTP 方法作为操作类型。
    /// </summary>
    private static readonly Dictionary<string, string> ActionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "POST", "Create" },
        { "PUT", "Update" },
        { "PATCH", "Update" },
        { "DELETE", "Delete" },
    };

    /// <summary>
    /// 审计操作类型到中文显示名称的映射，用于拼装审计描述。
    /// </summary>
    private static readonly Dictionary<string, string> ActionLabelMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "Create", "新增" },
        { "Update", "修改" },
        { "Delete", "删除" },
        { "Login", "登录" },
        { "Logout", "退出登录" },
    };

    /// <summary>
    /// 请求管道中的下一个中间件委托。
    /// </summary>
    private readonly RequestDelegate _next;

    /// <summary>
    /// 日志记录器，用于记录审计日志异步写入失败等错误信息。
    /// </summary>
    private readonly ILogger<AuditLogMiddleware> _logger;

    /// <summary>
    /// 初始化操作审计日志中间件的新实例。
    /// </summary>
    /// <param name="next">请求管道中的下一个中间件委托。</param>
    /// <param name="logger">日志记录器。</param>
    public AuditLogMiddleware(RequestDelegate next, ILogger<AuditLogMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>
    /// 处理 HTTP 请求并记录写操作审计信息。
    /// </summary>
    /// <param name="context">当前 HTTP 请求上下文。</param>
    /// <param name="scopeFactory">服务作用域工厂，用于在后台任务中创建独立作用域写入审计日志。</param>
    /// <remarks>
    /// 非 <c>/api/v</c> 路径或 GET 请求将直接放行；写操作的响应体先缓存再回写，确保状态码可被读取。
    /// 若下游抛出未处理异常，会在记录审计日志后通过异常分发信息重新抛出，保持原始堆栈。
    /// </remarks>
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

    /// <summary>
    /// 对请求体中的敏感字段进行脱敏：非 JSON 内容直接以占位文本替换，JSON 内容中的敏感字段值替换为掩码。
    /// </summary>
    /// <param name="raw">原始请求体文本。</param>
    /// <returns>脱敏后的请求体；输入为空时原样返回，非 JSON 时返回 <c>[non-json body omitted]</c>。</returns>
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

    /// <summary>
    /// 递归遍历 JSON 节点，将字段名包含敏感关键字的对象属性值替换为掩码 <c>***</c>，并继续处理嵌套对象与数组。
    /// </summary>
    /// <param name="node">待处理的 JSON 节点；为 <c>null</c> 时直接返回。</param>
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
