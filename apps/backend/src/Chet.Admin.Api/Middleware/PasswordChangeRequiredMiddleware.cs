using Chet.Admin.Api.Responses;

namespace Chet.Admin.Api.Middleware;

/// <summary>
/// 当用户被标记为必须修改密码或密码过期时，只允许访问改密/登出/个人信息等必要接口。
/// </summary>
public sealed class PasswordChangeRequiredMiddleware
{
    private const string FlagKey = "MustChangePassword";

    private static readonly string[] AllowedPathSuffixes =
    {
        "/auth/change-password",
        "/auth/force-change-password",
        "/auth/logout",
        "/auth/user-info",
        "/auth/profile",
        "/auth/captcha",
    };

    private readonly RequestDelegate _next;

    public PasswordChangeRequiredMiddleware(RequestDelegate next)
    {
        _next = next;
    }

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
