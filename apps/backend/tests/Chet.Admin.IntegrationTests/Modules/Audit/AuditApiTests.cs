namespace Chet.Admin.IntegrationTests.Modules.Audit;

public sealed class AuditApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    public AuditApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Paged_audit_logs_should_return_success()
    {
        await AssertAuthorizedGetAsync("/api/v1/auditlogs/paged?pageNumber=1&pageSize=10");
    }
}
