using System.Net;
using System.Net.Http.Headers;

namespace Chet.Admin.IntegrationTests;

public sealed class ModuleApiCoverageTests : IClassFixture<ApiSmokeTests.ApiFactory>
{
    private readonly HttpClient _client;
    private readonly ApiSmokeTests.ApiFactory _factory;

    public ModuleApiCoverageTests(ApiSmokeTests.ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("/api/v1/auth/user-info")]
    [InlineData("/api/v1/users/paged?pageNumber=1&pageSize=10")]
    [InlineData("/api/v1/roles/paged?pageNumber=1&pageSize=10")]
    [InlineData("/api/v1/menus/tree")]
    [InlineData("/api/v1/departments/tree")]
    [InlineData("/api/v1/dictionaries")]
    [InlineData("/api/v1/dashboard/stats")]
    [InlineData("/api/v1/notifications/unread-count")]
    [InlineData("/api/v1/auditlogs/paged?pageNumber=1&pageSize=10")]
    [InlineData("/api/v1/files")]
    [InlineData("/api/v1/onlineusers")]
    public async Task Module_get_endpoint_should_return_success(string path)
    {
        var token = await _factory.GetAdminTokenAsync(_client);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

}
