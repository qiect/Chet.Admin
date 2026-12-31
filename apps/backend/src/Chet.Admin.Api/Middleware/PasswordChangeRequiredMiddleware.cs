using Chet.Admin.Api.Responses;

namespace Chet.Admin.Api.Middleware;

/// <summary>
/// 当用户被标记为必须修改密码或密码过期时，只允许访问改密/登出/个人信息等必要接口。
/// </summary>
public sealed class PasswordChangeRequiredMiddleware
{
    /// <summary>
    /// <see cref="HttpContext.Items"/> 中的键名，与 JWT 令牌校验阶段写入的「必须修改密码」标记保持一致。
    /// </summary>
    private const string FlagKey = "MustChangePassword";

    /// <summary>
    /// 允许在必须修改密码状态下访问的路径后缀白名单，覆盖改密、登出、个人信息与验证码等接口。
    /// </summary>
    private static readonly string[] AllowedPathSuffixes =
    {
        "/auth/change-password",
        "/auth/force-change-password",
        "/auth/logout",
        "/auth/user-info",
        "/auth/profile",
        "/auth/captcha",
    };

    /// <summary>
    /// 请求管道中的下一个中间件委托。
    /// </summary>
    private readonly RequestDelegate _next;

    /// <summary>
    /// 初始化强制修改密码校验中间件的新实例。
    /// </summary>
    /// <param name="next">请求管道中的下一个中间件委托。</param>
    public PasswordChangeRequiredMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// 校验当前已认证用户是否被标记为必须修改密码；若是且请求路径不在白名单内，则返回 403 并提示先修改密码。
    /// </summary>
    /// <param name="context">当前 HTTP 请求上下文，需已包含认证结果与令牌校验阶段写入的标记。</param>
    /// <returns>表示异步处理过程的任务。</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && context.Items.TryGetValue(FlagKey, out var flag)
            && flag is true)
        {
            var path = context.Request.Path.Value ?? string.Empty;
            if (!AllowedPathSuffixes.Any(suffix => path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(ApiResponse.Error("密码已过期或需要修改，请先修改密码", StatusCodes.Status403Forbidden));
                return;
            }
        }

        await _next(context);
    }
}
