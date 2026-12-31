using System.Security.Claims;
using Chet.Admin.Application.Abstractions;

namespace Chet.Admin.Api.Authorization;

/// <summary>
/// 基于 <see cref="IHttpContextAccessor"/> 的当前用户访问器，从 HTTP 请求上下文的 <see cref="ClaimsPrincipal"/> 中读取身份信息。
/// </summary>
/// <remarks>
/// 作为 <see cref="ICurrentUser"/> 的请求作用域实现，仅在存在活跃 HTTP 请求时有效；后台任务等无请求场景下所有成员将返回空值或 false。
/// </remarks>
public sealed class HttpContextCurrentUser : ICurrentUser
{
    /// <summary>
    /// HTTP 上下文访问器，用于获取当前请求对应的用户主体。
    /// </summary>
    private readonly IHttpContextAccessor _httpContextAccessor;

    /// <summary>
    /// 初始化当前用户访问器的新实例。
    /// </summary>
    /// <param name="httpContextAccessor">HTTP 上下文访问器，用于解析当前请求的用户主体。</param>
    public HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// 获取当前请求的用户主体；当不存在 HTTP 上下文时返回 <c>null</c>。
    /// </summary>
    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    /// <summary>
    /// 获取当前已认证用户的标识；优先读取 <see cref="ClaimTypes.NameIdentifier"/> 声明，缺失时回退到 JWT 的 <c>sub</c> 声明。
    /// 声明缺失或无法解析为整数时返回 <c>null</c>。
    /// </summary>
    public int? UserId
    {
        get
        {
            var value = Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? Principal?.FindFirst("sub")?.Value;
            return int.TryParse(value, out var userId) ? userId : null;
        }
    }

    /// <summary>
    /// 获取当前用户的显示名称，取自 <see cref="ClaimTypes.Name"/> 声明；声明不存在时返回 <c>null</c>。
    /// </summary>
    public string? Name => Principal?.FindFirst(ClaimTypes.Name)?.Value;

    /// <summary>
    /// 获取当前请求是否已通过身份认证；不存在用户主体或未认证时返回 <c>false</c>。
    /// </summary>
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;
}
