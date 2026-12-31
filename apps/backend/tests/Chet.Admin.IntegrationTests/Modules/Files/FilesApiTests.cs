namespace Chet.Admin.IntegrationTests.Modules.Files;

public sealed class FilesApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    public FilesApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task File_list_should_return_success()
    {
        await AssertAuthorizedGetAsync("/api/v1/files");
    }
}
