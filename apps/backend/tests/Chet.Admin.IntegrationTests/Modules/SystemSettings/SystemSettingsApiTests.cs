namespace Chet.Admin.IntegrationTests.Modules.SystemSettings;

public sealed class SystemSettingsApiTests : ApiModuleTestBase, IClassFixture<ApiSmokeTests.ApiFactory>
{
    public SystemSettingsApiTests(ApiSmokeTests.ApiFactory factory) : base(factory)
    {
    }

    [Theory]
    [InlineData("/api/v1/dictionaries")]
    [InlineData("/api/v1/dashboard/stats")]
    [InlineData("/api/v1/notifications/unread-count")]
    public async Task System_settings_get_endpoint_should_return_success(string path)
    {
        await AssertAuthorizedGetAsync(path);
    }
}
