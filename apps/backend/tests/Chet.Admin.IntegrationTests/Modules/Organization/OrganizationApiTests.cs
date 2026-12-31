namespace Chet.Admin.IntegrationTests.Modules.Organization;

public sealed class OrganizationApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    public OrganizationApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Department_tree_should_return_success()
    {
        await AssertAuthorizedGetAsync("/api/v1/departments/tree");
    }
}
