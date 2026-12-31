using System.Net;
using System.Net.Http.Headers;

namespace Chet.Admin.IntegrationTests.Modules;

/// <summary>
/// 所有模块 API 集成测试的公共基类。
/// 统一处理测试数据库、管理员登录和 Bearer token，模块测试只声明自己的接口场景。
/// </summary>
public abstract class ApiModuleTestBase
{
    private readonly ApiSmokeTests.ApiFactory _factory;
    protected HttpClient Client { get; }

    protected ApiModuleTestBase(ApiSmokeTests.ApiFactory factory)
    {
        _factory = factory;
        Client = factory.CreateClient();
        Client.DefaultRequestHeaders.Add("X-Forwarded-For", $"module-test-{Guid.NewGuid():N}");
    }

    protected async Task AssertAuthorizedGetAsync(string path)
    {
        var token = await _factory.GetAdminTokenAsync(Client);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
