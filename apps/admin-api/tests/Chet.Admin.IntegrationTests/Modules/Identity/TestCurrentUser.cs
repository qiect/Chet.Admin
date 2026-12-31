using Chet.Admin.Application.Abstractions;

namespace Chet.Admin.IntegrationTests.Modules.Identity;

/// <summary>
/// 集成测试使用的当前用户假实现，默认模拟已认证且用户标识为 1 的调用者，可按需覆盖用户标识。
/// </summary>
public sealed class TestCurrentUser : ICurrentUser
{
    /// <summary>
    /// 当前用户标识，默认值为 1，测试可通过赋值切换为其他用户。
    /// </summary>
    public int? UserId { get; set; } = 1;

    /// <summary>
    /// 当前用户显示名称，固定返回测试标识 <c>Test</c>。
    /// </summary>
    public string? Name => "Test";

    /// <summary>
    /// 表示当前用户始终处于已认证状态。
    /// </summary>
    public bool IsAuthenticated => true;
}
