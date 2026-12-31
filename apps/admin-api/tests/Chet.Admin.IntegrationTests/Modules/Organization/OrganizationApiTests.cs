namespace Chet.Admin.IntegrationTests.Modules.Organization;

/// <summary>
/// 组织架构模块 API 集成测试，验证部门树查询接口在管理员授权后可正常访问。
/// </summary>
public sealed class OrganizationApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    /// <summary>
    /// 注入共享的测试应用工厂，由基类初始化带授权能力的 HTTP 客户端。
    /// </summary>
    public OrganizationApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// 验证管理员携带 Bearer 令牌访问部门树接口时应返回成功状态码。
    /// </summary>
    [Fact]
    public async Task Department_tree_should_return_success()
    {
        await AssertAuthorizedGetAsync("/api/v1/departments/tree");
    }
}
