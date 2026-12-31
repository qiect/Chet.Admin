using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Identity.Services;

namespace Chet.Admin.UnitTests.Modules.Identity;

/// <summary>
/// 密码服务单元测试，验证密码复杂度策略校验、哈希与验证的往返一致性以及非法明文输入校验。
/// </summary>
public sealed class PasswordServiceTests
{
    /// <summary>
    /// 使用默认应用配置创建的密码服务实例，供哈希与验证相关测试复用。
    /// </summary>
    private readonly PasswordService _service = new(new AppSettings());

    /// <summary>
    /// 验证在最小长度 10 且要求大写字母、数字与特殊字符的策略下，全小写、过短或缺少数字的密码均抛出 <see cref="Chet.Admin.Application.Common.BadRequestException"/>，而满足策略的密码应通过校验。
    /// </summary>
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

    /// <summary>
    /// 验证合法密码哈希后不等于明文，使用原密码校验应返回 <c>true</c>，使用错误密码校验应返回 <c>false</c>。
    /// </summary>
    [Fact]
    public void Hash_and_verify_should_round_trip_a_valid_password()
    {
        var hash = _service.Hash("Admin@123");

        Assert.NotEqual("Admin@123", hash);
        Assert.True(_service.Verify("Admin@123", hash));
        Assert.False(_service.Verify("Wrong@123", hash));
    }

    /// <summary>
    /// 验证对空字符串或长度不足的密码执行哈希时应抛出 <see cref="ArgumentException"/>。
    /// </summary>
    /// <param name="password">待哈希的非法密码明文。</param>
    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    public void Hash_should_reject_invalid_passwords(string password)
    {
        Assert.Throws<ArgumentException>(() => _service.Hash(password));
    }
}
