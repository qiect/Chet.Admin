using System.Net;
using System.Net.Http.Headers;

namespace Chet.Admin.IntegrationTests.Modules;

/// <summary>
/// 所有模块 API 集成测试的公共基类。
/// 统一处理测试数据库、管理员登录和 Bearer token，模块测试只声明自己的接口场景。
/// </summary>
public abstract class ApiModuleTestBase
{
    /// <summary>
    /// 集成测试应用工厂，用于获取管理员令牌等测试辅助能力。
    /// </summary>
    private readonly ApiSmokeTests.ApiFactory _factory;

    /// <summary>
    /// 指向测试主机内存服务器的 HTTP 客户端，已附带唯一的 X-Forwarded-For 请求头以隔离限流计数。
    /// </summary>
    protected HttpClient Client { get; }

    /// <summary>
    /// 初始化模块测试基类：创建测试客户端并设置独立的客户端标识。
    /// </summary>
    /// <param name="factory">集成测试应用工厂实例。</param>
    protected ApiModuleTestBase(ApiSmokeTests.ApiFactory factory)
    {
        _factory = factory;
        Client = factory.CreateClient();
        Client.DefaultRequestHeaders.Add("X-Forwarded-For", $"module-test-{Guid.NewGuid():N}");
    }

    /// <summary>
    /// 以管理员身份请求指定 GET 接口，并断言响应状态码为 200 OK。
    /// </summary>
    /// <param name="path">待访问的相对 API 路径。</param>
    protected async Task AssertAuthorizedGetAsync(string path)
    {
        var token = await _factory.GetAdminTokenAsync(Client);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
