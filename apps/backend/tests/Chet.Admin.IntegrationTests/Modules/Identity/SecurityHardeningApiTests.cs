using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Chet.Admin.IntegrationTests.Modules.Identity;

public sealed class SecurityHardeningApiTests : IClassFixture<ApiSmokeTests.ApiFactory>
{
    private readonly ApiSmokeTests.ApiFactory _factory;
    private readonly HttpClient _client;

    public SecurityHardeningApiTests(ApiSmokeTests.ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Public_register_endpoint_should_be_removed()
    {
        using var response = await _client.PostAsync(
            "/api/v1/auth/register",
            new StringContent(
                "{\"name\":\"attacker\",\"email\":\"attacker@example.com\",\"password\":\"Passw0rd!\"}",
                Encoding.UTF8,
                "application/json"));

        Assert.True(
            response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed,
            $"Unexpected status code: {response.StatusCode}");
    }

    [Fact]
    public async Task Normal_user_should_only_see_self_and_be_denied_admin_actions()
    {
        var token = await LoginAsync("user@example.com", "User@123");

        using var listRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/users/paged?pageNumber=1&pageSize=10");
        listRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var listResponse = await _client.SendAsync(listRequest);
        listResponse.EnsureSuccessStatusCode();
        using var listJson = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        var items = listJson.RootElement.GetProperty("data").GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("user@example.com", items[0].GetProperty("email").GetString());

        using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/users/1");
        deleteRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var deleteResponse = await _client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.Forbidden, deleteResponse.StatusCode);

        using var rolesRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/users/2/roles")
        {
            Content = new StringContent("[1]", Encoding.UTF8, "application/json"),
        };
        rolesRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var rolesResponse = await _client.SendAsync(rolesRequest);
        Assert.Equal(HttpStatusCode.Forbidden, rolesResponse.StatusCode);
    }

    [Fact]
    public async Task Logout_should_revoke_access_and_refresh_tokens()
    {
        var (accessToken, refreshToken) = await LoginPairAsync("admin@example.com", "Admin@123");

        using var beforeRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/user-info");
        beforeRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var beforeResponse = await _client.SendAsync(beforeRequest);
        Assert.Equal(HttpStatusCode.OK, beforeResponse.StatusCode);

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logoutRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var logoutResponse = await _client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.OK, logoutResponse.StatusCode);

        using var afterRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/user-info");
        afterRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var afterResponse = await _client.SendAsync(afterRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, afterResponse.StatusCode);

        using var refreshResponse = await _client.PostAsync(
            "/api/v1/auth/refresh-token",
            new StringContent(
                JsonSerializer.Serialize(new { accessToken, refreshToken }),
                Encoding.UTF8,
                "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task Change_password_with_weak_password_should_be_rejected()
    {
        var token = await LoginAsync("admin@example.com", "Admin@123");
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/auth/change-password")
        {
            Content = new StringContent(
                "{\"oldPassword\":\"Admin@123\",\"newPassword\":\"12345\"}",
                Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var (accessToken, _) = await LoginPairAsync(email, password);
        return accessToken;
    }

    private async Task<(string AccessToken, string RefreshToken)> LoginPairAsync(string email, string password)
    {
        using var response = await _client.PostAsync(
            "/api/v1/auth/login",
            new StringContent(
                JsonSerializer.Serialize(new { email, password }),
                Encoding.UTF8,
                "application/json"));
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = json.RootElement.GetProperty("data");
        return (data.GetProperty("accessToken").GetString()!, data.GetProperty("refreshToken").GetString()!);
    }
}
