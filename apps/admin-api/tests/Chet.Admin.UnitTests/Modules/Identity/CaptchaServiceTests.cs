using Chet.Admin.Application.Modules.Identity.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chet.Admin.UnitTests.Modules.Identity;

/// <summary>
/// 验证码服务单元测试，验证一次性与大小写不敏感校验、PNG 位图渲染以及 SVG 响应不泄露明文答案。
/// </summary>
public sealed class CaptchaServiceTests
{
    /// <summary>
    /// 验证同一验证码首次校验成功后再次校验失败，且大小写不敏感匹配。
    /// </summary>
    [Fact]
    public void Validate_should_be_single_use_and_case_insensitive()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new CaptchaService(cache, NullLogger<CaptchaService>.Instance);
        var (id, code) = service.Generate();

        Assert.True(service.Validate(id, code.ToLowerInvariant()));
        Assert.False(service.Validate(id, code));
    }

    /// <summary>
    /// 验证 SVG 响应内嵌 PNG 位图而不是明文文本节点，且不包含验证码字符。
    /// </summary>
    [Fact]
    public void CaptchaSvg_should_embed_png_and_not_leak_code_as_text()
    {
        var svg = CaptchaSvg.Render("AB12");

        Assert.Contains("data:image/png;base64,", svg);
        Assert.DoesNotContain("<text", svg);
        Assert.DoesNotContain("AB12", svg);
    }

    /// <summary>
    /// 验证 PNG 渲染器输出合法 PNG 文件头。
    /// </summary>
    [Fact]
    public void CaptchaPngRenderer_should_produce_valid_png()
    {
        var png = CaptchaPngRenderer.Render("XY89");

        Assert.True(png.Length > 8);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
    }
}
