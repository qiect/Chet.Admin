namespace Chet.Admin.IntegrationTests.Modules.SystemSettings;

/// <summary>
/// 系统设置模块 API 集成测试，验证数据字典、仪表盘统计与未读通知数量等查询接口在管理员授权后可正常访问。
/// </summary>
public sealed class SystemSettingsApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    /// <summary>
    /// 注入共享的测试应用工厂，由基类初始化带授权能力的 HTTP 客户端。
    /// </summary>
    public SystemSettingsApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// 验证以管理员令牌访问指定的系统设置查询接口（数据字典、仪表盘统计、未读通知数量）时应返回成功状态码。
    /// </summary>
    /// <param name="path">待验证的系统设置模块查询接口路径。</param>
    [Theory]
    [InlineData("/api/v1/dictionaries")]
    [InlineData("/api/v1/dashboard/stats")]
    [InlineData("/api/v1/notifications/unread-count")]
    public async Task System_settings_get_endpoint_should_return_success(string path)
    {
        await AssertAuthorizedGetAsync(path);
    }
}
