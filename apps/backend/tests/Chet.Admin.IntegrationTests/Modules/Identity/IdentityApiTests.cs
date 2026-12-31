namespace Chet.Admin.IntegrationTests.Modules.Identity;

/// <summary>
/// 身份模块 API 集成测试，验证当前用户信息、用户分页与在线用户列表等查询接口在管理员授权后可正常访问。
/// </summary>
public sealed class IdentityApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    /// <summary>
    /// 注入共享的测试应用工厂，由基类初始化带授权能力的 HTTP 客户端。
    /// </summary>
    public IdentityApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// 验证以管理员令牌访问指定的身份模块查询接口（当前用户信息、用户分页、在线用户）时应返回成功状态码。
    /// </summary>
    /// <param name="path">待验证的身份模块查询接口路径。</param>
    [Theory]
    [InlineData("/api/v1/auth/user-info")]
    [InlineData("/api/v1/users/paged?pageNumber=1&pageSize=10")]
    [InlineData("/api/v1/onlineusers")]
    public async Task Identity_get_endpoint_should_return_success(string path)
    {
        await AssertAuthorizedGetAsync(path);
    }
}
