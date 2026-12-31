using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Identity.Services;

/// <summary>
/// 验证码服务，基于内存缓存生成并校验一次性图形验证码。
/// </summary>
/// <remarks>
/// 验证码以 captcha:{Id} 为键缓存在内存中，有效期 5 分钟，校验后立即失效；服务以单例方式注册。
/// </remarks>
public class CaptchaService
{
    /// <summary>
    /// 内存缓存实例，用于存储验证码
    /// </summary>
    private readonly IMemoryCache _cache;

    /// <summary>
    /// 日志记录器
    /// </summary>
    private readonly ILogger<CaptchaService> _logger;

    /// <summary>
    /// 验证码字符集，剔除了 0、O、1、I、l 等易混淆字符
    /// </summary>
    private const string Chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";

    /// <summary>
    /// 初始化验证码服务
    /// </summary>
    /// <param name="cache">内存缓存实例</param>
    /// <param name="logger">日志记录器</param>
    public CaptchaService(IMemoryCache cache, ILogger<CaptchaService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// 生成验证码
    /// </summary>
    public (string Id, string Code) Generate()
    {
        var id = Guid.NewGuid().ToString("N");
        var code = new string(Enumerable.Range(0, 4).Select(_ => Chars[System.Security.Cryptography.RandomNumberGenerator.GetInt32(Chars.Length)]).ToArray());
        _cache.Set($"captcha:{id}", code, TimeSpan.FromMinutes(5));
        return (id, code);
    }

    /// <summary>
    /// 验证验证码
    /// </summary>
    public bool Validate(string? id, string? code)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(code)) return false;

        var cacheKey = $"captcha:{id}";
        if (_cache.TryGetValue(cacheKey, out string? cachedCode))
        {
            _cache.Remove(cacheKey); // 验证码使用后即失效
            return string.Equals(cachedCode, code, StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }
}
