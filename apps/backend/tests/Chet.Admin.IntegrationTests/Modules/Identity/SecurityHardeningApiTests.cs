using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Chet.Admin.IntegrationTests.Modules.Identity;

/// <summary>
/// 身份安全加固集成测试，验证公开注册接口已下线、普通用户数据隔离与越权拦截、注销令牌失效以及弱密码修改被拒绝等安全策略。
/// </summary>
public sealed class SecurityHardeningApiTests : IClassFixture<ApiSmokeTests.ApiFactory>
{
    /// <summary>
    /// 测试应用工厂，用于按需获取管理员令牌并创建测试客户端。
    /// </summary>
    private readonly ApiSmokeTests.ApiFactory _factory;

    /// <summary>
    /// 由应用工厂创建的 HTTP 客户端，用于发起安全相关请求。
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// 注入测试应用工厂并创建独立的 HTTP 客户端。
    /// </summary>
    public SecurityHardeningApiTests(ApiSmokeTests.ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    /// <summary>
    /// 验证向公开注册接口提交注册请求时应被拒绝，返回 404 或 405 而非成功创建用户。
    /// </summary>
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

    /// <summary>
    /// 验证普通用户登录后查询用户分页时仅能看到自身一条记录，且执行删除用户或分配角色等管理员操作时应返回 403。
    /// </summary>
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

    /// <summary>
    /// 验证注销后访问令牌立即失效：注销前访问当前用户接口应成功，注销后同一访问令牌返回 401，且使用已吊销令牌刷新也返回 401。
    /// </summary>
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

    /// <summary>
    /// 验证管理员提交不符合复杂度策略的新密码（长度不足 5 位）修改密码时，接口应返回 400 拒绝请求。
    /// </summary>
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

    /// <summary>
    /// 使用指定凭据登录并仅返回访问令牌。
    /// </summary>
    private async Task<string> LoginAsync(string email, string password)
    {
        var (accessToken, _) = await LoginPairAsync(email, password);
        return accessToken;
    }

    /// <summary>
    /// 使用指定凭据调用登录接口并返回访问令牌与刷新令牌，响应非成功状态码时抛出异常。
    /// </summary>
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
