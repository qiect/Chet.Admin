namespace Chet.Admin.IntegrationTests.Modules.Audit;

/// <summary>
/// 审计日志模块 API 集成测试，验证审计日志查询接口在管理员授权后可正常访问。
/// </summary>
public sealed class AuditApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    /// <summary>
    /// 注入共享的测试应用工厂，由基类初始化带授权能力的 HTTP 客户端。
    /// </summary>
    public AuditApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    /// <summary>
    /// 验证管理员携带 Bearer 令牌访问审计日志分页接口时应返回成功状态码。
    /// </summary>
    [Fact]
    public async Task Paged_audit_logs_should_return_success()
    {
        await AssertAuthorizedGetAsync("/api/v1/auditlogs/paged?pageNumber=1&pageSize=10");
    }
}
