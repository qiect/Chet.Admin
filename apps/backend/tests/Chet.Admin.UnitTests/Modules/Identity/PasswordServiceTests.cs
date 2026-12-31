using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Identity.Services;

namespace Chet.Admin.UnitTests.Modules.Identity;

public sealed class PasswordServiceTests
{
    private readonly PasswordService _service = new(new AppSettings());

    [Fact]
    public void Validate_should_enforce_configured_complexity_policy()
    {
        var service = new PasswordService(new AppSettings
        {
            PasswordPolicy = new PasswordPolicySettings
            {
                MinLength = 10,
                RequireUppercase = true,
                RequireDigit = true,
                RequireSpecialChar = true,
            },
        });

        Assert.Throws<Chet.Admin.Application.Common.BadRequestException>(() => service.Validate("alllowercase1!"));
        Assert.Throws<Chet.Admin.Application.Common.BadRequestException>(() => service.Validate("Short1!"));
        Assert.Throws<Chet.Admin.Application.Common.BadRequestException>(() => service.Validate("AllLettersNoDigit!"));
        service.Validate("Str0ngPassw0rd!");
    }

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
