namespace Chet.Admin.Application.Configuration
{
    /// <summary>
    /// 应用程序配置类，用于映射appsettings.json文件
    /// </summary>
    public class AppSettings
    {
        /// <summary>
        /// 数据库连接字符串
        /// </summary>
        public string? ConnectionStrings { get; set; }

        /// <summary>
        /// JWT配置设置
        /// </summary>
        public JwtSettings? Jwt { get; set; }

        /// <summary>
        /// Redis配置设置
        /// </summary>
        public RedisSettings? Redis { get; set; }

        /// <summary>
        /// 密码策略配置设置
        /// </summary>
        public PasswordPolicySettings? PasswordPolicy { get; set; }

        /// <summary>
        /// 文件存储配置设置
        /// </summary>
        public StorageSettings? Storage { get; set; }

        /// <summary>
        /// 验证码配置设置
        /// </summary>
        public CaptchaSettings? Captcha { get; set; }

        /// <summary>
        /// 登录锁定配置设置
        /// </summary>
        public LoginLockoutSettings? LoginLockout { get; set; }
    }

    /// <summary>
    /// JWT配置设置类
    /// </summary>
    public class JwtSettings
    {
        /// <summary>
        /// 是否启用JWT身份认证功能
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// JWT签名密钥，用于生成和验证令牌
        /// </summary>
        public string? Key { get; set; }

        /// <summary>
        /// JWT签名密钥，用于生成和验证令牌
        /// </summary>
        public string? SecretKey { get; set; }

        /// <summary>
        /// JWT令牌发行者
        /// </summary>
        public string? Issuer { get; set; }

        /// <summary>
        /// JWT令牌受众
        /// </summary>
        public string? Audience { get; set; }

        /// <summary>
        /// 访问令牌过期时间（分钟）
        /// </summary>
        public int AccessTokenExpirationMinutes { get; set; }

        /// <summary>
        /// 刷新令牌过期时间（天）
        /// </summary>
        public int RefreshTokenExpirationDays { get; set; }
    }

    /// <summary>
    /// Redis配置设置类
    /// </summary>
    public class RedisSettings
    {
        /// <summary>
        /// 是否启用Redis缓存功能
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Redis连接字符串
        /// </summary>
        public string? ConnectionString { get; set; }

        /// <summary>
        /// Redis实例名称，用于缓存键前缀
        /// </summary>
        public string? InstanceName { get; set; }
    }

    /// <summary>
    /// 密码策略配置设置类
    /// </summary>
    public class PasswordPolicySettings
    {
        /// <summary>
        /// 密码过期天数，0表示不过期
        /// </summary>
        public int ExpirationDays { get; set; } = 90;

        /// <summary>
        /// 密码最小长度
        /// </summary>
        public int MinLength { get; set; } = 6;

        /// <summary>
        /// 是否要求包含大写字母
        /// </summary>
        public bool RequireUppercase { get; set; } = false;

        /// <summary>
        /// 是否要求包含小写字母
        /// </summary>
        public bool RequireLowercase { get; set; } = false;

        /// <summary>
        /// 是否要求包含数字
        /// </summary>
        public bool RequireDigit { get; set; } = false;

        /// <summary>
        /// 是否要求包含特殊字符
        /// </summary>
        public bool RequireSpecialChar { get; set; } = false;
    }

    /// <summary>
    /// 文件存储配置设置类
    /// </summary>
    public class StorageSettings
    {
        /// <summary>
        /// 上传文件的存储目录，相对路径基于应用当前工作目录解析，默认为 data/uploads
        /// </summary>
        public string UploadsPath { get; set; } = "data/uploads";
    }

    /// <summary>
    /// 验证码配置设置类
    /// </summary>
    public class CaptchaSettings
    {
        /// <summary>
        /// 是否启用验证码校验，默认为 true
        /// </summary>
        public bool Enabled { get; set; } = true;
    }

    /// <summary>
    /// 登录锁定配置设置类
    /// </summary>
    public class LoginLockoutSettings
    {
        /// <summary>
        /// 连续登录失败达到该次数后锁定账户，默认为 5
        /// </summary>
        public int MaxFailCount { get; set; } = 5;

        /// <summary>
        /// 账户锁定时长（分钟），默认为 15
        /// </summary>
        public int LockMinutes { get; set; } = 15;
    }
}
