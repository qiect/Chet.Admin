using Chet.Admin.Application.Modules.Identity.Services;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Identity;

/// <summary>
/// 在线用户服务单元测试，验证用户上线状态维护、强制下线以及令牌吊销判定等行为。
/// </summary>
public sealed class OnlineUserServiceTests
{
    /// <summary>
    /// 验证用户上线后被强制下线时应从在线列表移除，且其在该时间点之前签发的令牌应被判定为已吊销；用户重新上线后新签发的令牌不应被误判为吊销。
    /// </summary>
    [Fact]
    public void ForceOffline_should_revoke_old_tokens_and_remove_online_user()
    {
        var service = new OnlineUserService(new Mock<ILogger<OnlineUserService>>().Object);
        var userId = Random.Shared.Next(100_000, 999_999);

        service.UserOnline(userId, "admin", "127.0.0.1");
        service.ForceOffline(userId);

        Assert.False(service.IsOnline(userId));
        Assert.True(service.IsTokenRevoked(userId, DateTime.UtcNow.AddMinutes(-1)));

        service.UserOnline(userId, "admin", "127.0.0.1");
        Assert.False(service.IsTokenRevoked(userId, DateTime.UtcNow));
        service.UserOffline(userId);
        service.RemoveFromBlacklist(userId);
    }
}
