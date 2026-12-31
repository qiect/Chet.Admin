using Chet.Admin.Application.Runtime.Modules.Identity.Services.Security;

namespace Chet.Admin.UnitTests.Modules.Identity;

public sealed class PasswordServiceTests
{
    private readonly PasswordService _service = new();

    [Fact]
    public void Hash_and_verify_should_round_trip_a_valid_password()
    {
        var hash = _service.Hash("Admin@123");

        Assert.NotEqual("Admin@123", hash);
        Assert.True(_service.Verify("Admin@123", hash));
        Assert.False(_service.Verify("Wrong@123", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    public void Hash_should_reject_invalid_passwords(string password)
    {
        Assert.Throws<ArgumentException>(() => _service.Hash(password));
    }
}
