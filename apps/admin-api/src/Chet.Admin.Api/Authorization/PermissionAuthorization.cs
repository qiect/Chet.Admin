using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Api.Authorization;

/// <summary>
/// 声明接口所需的权限码，权限码来自菜单按钮配置并写入 JWT 的 permission 声明。
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    /// <summary>
    /// 权限策略名称前缀，用于在 <see cref="PermissionPolicyProvider"/> 中识别按权限码动态生成的策略。
    /// </summary>
    public const string PolicyPrefix = "Permission:";

    /// <summary>
    /// 初始化权限要求特性，并根据权限码生成对应的策略名称。
    /// </summary>
    /// <param name="permission">接口所需的权限码，例如 <c>system:user:list</c>。</param>
    public RequirePermissionAttribute(string permission)
    {
        Policy = PolicyPrefix + permission;
    }
}

/// <summary>
/// 表示访问某个接口所需的权限码的授权要求。
/// </summary>
public sealed class PermissionRequirement : IAuthorizationRequirement
{
    /// <summary>
    /// 初始化权限要求的新实例。
    /// </summary>
    /// <param name="permission">要求用户具备的权限码。</param>
    public PermissionRequirement(string permission)
    {
        Permission = permission;
    }

    /// <summary>
    /// 获取要求用户具备的权限码。
    /// </summary>
    public string Permission { get; }
}

/// <summary>
/// 权限授权处理器：已认证用户只要具有 <c>admin</c> 角色或携带匹配的 <c>permission</c> 声明即视为满足要求。
/// </summary>
/// <remarks>
/// 权限码比较忽略大小写；未认证用户不会通过校验，也不会显式拒绝，由授权流程统一返回未授权结果。
/// </remarks>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    /// <summary>
    /// 异步判断当前用户是否满足指定的权限要求。
    /// </summary>
    /// <param name="context">授权处理上下文，包含当前用户及授权结果。</param>
    /// <param name="requirement">本次需要校验的权限要求。</param>
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            return Task.CompletedTask;
        }

        if (user.IsInRole("admin")
            || user.FindAll("permission").Any(claim => string.Equals(claim.Value, requirement.Permission, StringComparison.OrdinalIgnoreCase)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// 权限策略提供器：按需将带 <see cref="RequirePermissionAttribute.PolicyPrefix"/> 前缀的策略名解析为授权策略，
/// 其余策略名回退到默认策略提供器处理。
/// </summary>
public sealed class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    /// <summary>
    /// 默认授权策略提供器，用于处理未被动态解析的常规策略名。
    /// </summary>
    private readonly DefaultAuthorizationPolicyProvider _fallback;

    /// <summary>
    /// 初始化权限策略提供器的新实例。
    /// </summary>
    /// <param name="options">授权配置选项，用于构造默认策略提供器。</param>
    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        _fallback = new DefaultAuthorizationPolicyProvider(options);
    }

    /// <summary>
    /// 获取默认授权策略。
    /// </summary>
    /// <returns>默认授权策略。</returns>
    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();

    /// <summary>
    /// 获取后备授权策略。
    /// </summary>
    /// <returns>后备授权策略；未配置时返回 <c>null</c>。</returns>
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    /// <summary>
    /// 按策略名获取授权策略；若策略名以权限前缀开头，则动态构建要求已认证用户并携带对应权限要求的策略。
    /// </summary>
    /// <param name="policyName">待解析的策略名称。</param>
    /// <returns>匹配的授权策略；无法识别时委托给默认提供器，可能返回 <c>null</c>。</returns>
    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(RequirePermissionAttribute.PolicyPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var permission = policyName[RequirePermissionAttribute.PolicyPrefix.Length..];
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permission))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return _fallback.GetPolicyAsync(policyName);
    }
}
