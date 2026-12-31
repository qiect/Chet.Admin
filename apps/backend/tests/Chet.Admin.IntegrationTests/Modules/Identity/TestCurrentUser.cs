using Chet.Admin.Application.Abstractions;

namespace Chet.Admin.IntegrationTests.Modules.Identity;

public sealed class TestCurrentUser : ICurrentUser
{
    public int? UserId { get; set; } = 1;
    public string? Name => "Test";
    public bool IsAuthenticated => true;
}
