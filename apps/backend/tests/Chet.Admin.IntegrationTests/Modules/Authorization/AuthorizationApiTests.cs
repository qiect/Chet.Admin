namespace Chet.Admin.IntegrationTests.Modules.Authorization;

public sealed class AuthorizationApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    public AuthorizationApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    [Theory]
    [InlineData("/api/v1/roles/paged?pageNumber=1&pageSize=10")]
    [InlineData("/api/v1/menus/tree")]
    public async Task Authorization_get_endpoint_should_return_success(string path)
    {
        await AssertAuthorizedGetAsync(path);
    }
}
