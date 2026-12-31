namespace Chet.Admin.Application.Abstractions;

/// <summary>
/// 当前登录用户上下文，由表示层从认证票据中填充。
/// </summary>
public interface ICurrentUser
{
    int? UserId { get; }
    string? Name { get; }
    bool IsAuthenticated { get; }
}
