using System.Security.Cryptography;
using System.Text;

namespace Chet.Admin.Application.Common;

/// <summary>
/// 一次性凭据（刷新令牌等）的摘要工具，数据库只保存摘要，不保存原文。
/// </summary>
public static class TokenHashing
{
    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
