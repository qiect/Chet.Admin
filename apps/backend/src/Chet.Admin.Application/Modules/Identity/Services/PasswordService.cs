using Chet.Admin.Application.Common;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Identity.Contracts;

namespace Chet.Admin.Application.Modules.Identity.Services;

/// <summary>
/// 密码服务实现，基于 BCrypt 提供密码哈希与校验，并依据配置的密码策略校验密码复杂度。
/// </summary>
public class PasswordService : IPasswordService
{
    /// <summary>
    /// BCrypt 哈希工作因子（计算成本）
    /// </summary>
    private const int WorkFactor = 12;

    /// <summary>
    /// BCrypt 可处理的最大密码字节长度
    /// </summary>
    private const int MaximumLength = 72;

    /// <summary>
    /// 应用配置，用于读取密码策略
    /// </summary>
    private readonly AppSettings _appSettings;

    /// <summary>
    /// 初始化密码服务
    /// </summary>
    /// <param name="appSettings">应用配置，用于读取密码策略设置</param>
    public PasswordService(AppSettings appSettings)
    {
        _appSettings = appSettings;
    }

    /// <summary>
    /// 对密码进行 BCrypt 哈希，用于新密码或重置密码的持久化。
    /// </summary>
    /// <param name="password">明文密码，不能为空且长度至少为 6 位</param>
    /// <returns>BCrypt 密码哈希字符串</returns>
    /// <exception cref="ArgumentException">密码为空或长度不足 6 位时抛出</exception>
    public string Hash(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Password cannot be empty", nameof(password));
        if (password.Length < 6)
            throw new ArgumentException("Password must be at least 6 characters", nameof(password));
        return global::BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }

    /// <summary>
    /// 校验明文密码与 BCrypt 哈希是否匹配；输入为空或哈希格式无效时返回 false，不抛出异常。
    /// </summary>
    /// <param name="password">待校验的明文密码</param>
    /// <param name="hash">已存储的密码哈希</param>
    /// <returns>校验通过返回 true，否则返回 false</returns>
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

    /// <summary>
    /// 按密码策略校验密码复杂度：长度下限取 6 与配置值的较大者，并依次校验上限、大小写字母、数字与特殊字符要求。
    /// 未配置密码策略时使用默认策略。
    /// </summary>
    /// <param name="password">待校验的明文密码</param>
    /// <exception cref="BadRequestException">密码长度或字符组成不满足密码策略时抛出，异常信息说明具体不满足项</exception>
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
