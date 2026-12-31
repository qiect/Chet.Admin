namespace Chet.Admin.IntegrationTests.Modules.Authorization;

/// <summary>
/// 授权模块 API 集成测试，验证角色分页与菜单树等授权相关查询接口在管理员授权后可正常访问。
/// </summary>
public sealed class AuthorizationApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    /// <summary>
    /// 注入共享的测试应用工厂，由基类初始化带授权能力的 HTTP 客户端。
    /// </summary>
    public AuthorizationApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// 验证以管理员令牌访问指定的授权查询接口（角色分页、菜单树）时应返回成功状态码。
    /// </summary>
    /// <param name="path">待验证的授权模块查询接口路径。</param>
    [Theory]
    [InlineData("/api/v1/roles/paged?pageNumber=1&pageSize=10")]
    [InlineData("/api/v1/menus/tree")]
    public async Task Authorization_get_endpoint_should_return_success(string path)
    {
        await AssertAuthorizedGetAsync(path);
    }
}
