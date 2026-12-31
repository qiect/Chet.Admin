using Chet.Admin.Application.Common;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Identity.Contracts;

namespace Chet.Admin.Application.Modules.Identity.Services;

public class PasswordService : IPasswordService
{
    private const int WorkFactor = 12;
    private const int MaximumLength = 72;

    private readonly AppSettings _appSettings;

    public PasswordService(AppSettings appSettings)
    {
        _appSettings = appSettings;
    }

    public string Hash(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Password cannot be empty", nameof(password));
        if (password.Length < 6)
            throw new ArgumentException("Password must be at least 6 characters", nameof(password));
        return global::BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }

    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(hash))
            return false;
        try
        {
            return global::BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch
        {
            return false;
        }
    }

    public void Validate(string password)
    {
        var policy = _appSettings.PasswordPolicy ?? new PasswordPolicySettings();
        var minLength = Math.Max(6, policy.MinLength);

        if (string.IsNullOrWhiteSpace(password) || password.Length < minLength)
        {
            throw new BadRequestException($"密码长度不能少于 {minLength} 位");
        }

        if (password.Length > MaximumLength)
        {
            throw new BadRequestException($"密码长度不能超过 {MaximumLength} 位");
        }

        if (policy.RequireUppercase && !password.Any(char.IsUpper))
        {
            throw new BadRequestException("密码必须包含大写字母");
        }

        if (policy.RequireLowercase && !password.Any(char.IsLower))
        {
            throw new BadRequestException("密码必须包含小写字母");
        }

        if (policy.RequireDigit && !password.Any(char.IsDigit))
        {
            throw new BadRequestException("密码必须包含数字");
        }

        if (policy.RequireSpecialChar && password.All(c => char.IsLetterOrDigit(c)))
        {
            throw new BadRequestException("密码必须包含特殊字符");
        }
    }
}
