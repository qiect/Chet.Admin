namespace Chet.Admin.IntegrationTests.Modules.Identity;

public sealed class IdentityApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    public IdentityApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    [Theory]
    [InlineData("/api/v1/auth/user-info")]
    [InlineData("/api/v1/users/paged?pageNumber=1&pageSize=10")]
    [InlineData("/api/v1/onlineusers")]
    public async Task Identity_get_endpoint_should_return_success(string path)
    {
        await AssertAuthorizedGetAsync(path);
    }
}
