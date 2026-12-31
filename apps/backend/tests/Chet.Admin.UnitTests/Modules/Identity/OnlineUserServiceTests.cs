using Chet.Admin.Application.Runtime.Modules.Identity.Services.User;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Identity;

public sealed class OnlineUserServiceTests
{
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
