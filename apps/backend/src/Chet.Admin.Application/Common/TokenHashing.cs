using System.Security.Cryptography;
using System.Text;

namespace Chet.Admin.Application.Common;

/// <summary>
/// 一次性凭据（刷新令牌等）的摘要工具，数据库只保存摘要，不保存原文。
/// </summary>
public static class TokenHashing
{
    /// <summary>
    /// 计算凭据原文的 SHA-256 摘要，并以大写十六进制字符串返回。
    /// 用于刷新令牌等一次性凭据的持久化比对，避免数据库中保存明文。
    /// </summary>
    /// <param name="token">待计算摘要的凭据原文，不能为 null、空字符串或空白字符</param>
    /// <returns>原文 UTF-8 编码后的大写十六进制 SHA-256 摘要</returns>
    /// <exception cref="ArgumentNullException">当 <paramref name="token"/> 为 null 时抛出</exception>
    /// <exception cref="ArgumentException">当 <paramref name="token"/> 为空字符串或仅包含空白字符时抛出</exception>
    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
