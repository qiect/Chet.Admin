using Chet.Admin.Domain.Identity;

namespace Chet.Admin.Domain.Identity;

/// <summary>
/// 用户实体。包含敏感字段（PasswordHash、RefreshToken），禁止直接序列化返回客户端，应映射为 DTO。
/// </summary>
public class UserEntity : BaseEntity
{
    /// <summary>
    /// 用户显示名称
    /// <para>
    /// 用户的真实姓名或昵称，用于在系统中标识和展示用户身份。
    /// 此字段没有唯一性要求，多个用户可以使用相同的名称。
    /// </para>
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 用户邮箱地址
    /// <para>
    /// 用户的主要登录凭证和联系方式。
    /// 在数据库中配置了UNIQUE约束，确保每个邮箱只能注册一个账户。
    /// 用于登录认证、密码重置、通知推送等场景。
    /// </para>
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// 密码哈希值（BCrypt格式）
    /// <para>
    /// 存储用户密码的BCrypt哈希值，而非明文密码。
    /// 格式为：$2a$12$...
    /// 其中：
    /// - $2a$：BCrypt算法标识符
    /// - 12：工作因子（cost factor）
    /// - 后续22字符：盐值（salt）
    /// - 剩余31字符：密码哈希
    /// </para>
    /// 
    /// <para>安全特性：</para>
    /// <list type="bullet">
    ///   <item><description>单向哈希：无法从哈希值还原原始密码</description></item>
    ///   <item><description>内置盐值：每次哈希自动生成唯一盐值，防止彩虹表攻击</description></item>
    ///   <item><description>自适应成本：可调整计算复杂度以抵抗硬件性能提升</description></item>
    /// </list>
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// 刷新令牌（Refresh Token）
    /// <para>
    /// 存储用户当前的刷新令牌值。
    /// 当Access Token过期后，客户端可使用此令牌获取新的令牌对。
    /// 每次成功刷新后会生成新的Refresh Token并更新此字段（Rotation机制）。
    /// </para>
    /// </summary>
    public string? RefreshToken { get; set; }

    /// <summary>
    /// 刷新令牌过期时间
    /// <para>
    /// 当前Refresh Token的有效期截止时间。
    /// 超过此时间后，Refresh Token将失效，用户需要重新登录。
    /// 默认有效期为7天（可通过配置调整）。
    /// </para>
    /// </summary>
    public DateTime? RefreshTokenExpiryTime { get; set; }

    /// <summary>
    /// 用户头像URL
    /// </summary>
    public string? Avatar { get; set; }

    /// <summary>
    /// 部门ID
    /// </summary>
    public int? DepartmentId { get; set; }

    /// <summary>
    /// 用户角色关联
    /// </summary>
    public List<UserRoleEntity> UserRoles { get; set; } = [];

    /// <summary>连续登录失败次数</summary>
    public int LoginFailCount { get; set; } = 0;

    /// <summary>锁定截止时间</summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>密码最后修改时间</summary>
    public DateTime? PasswordChangedAt { get; set; }

    /// <summary>是否需要强制修改密码</summary>
    public bool MustChangePassword { get; set; } = false;

    /// <summary>令牌版本号：登出、改密、强制下线、角色或权限变更时递增，使旧令牌立即失效</summary>
    public int TokenVersion { get; set; }
}
