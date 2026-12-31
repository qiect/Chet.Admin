using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Chet.Admin.IntegrationTests.Modules;
/// <summary>
/// API 冒烟测试，通过 <see cref="ApiSmokeTests.ApiFactory"/> 启动完整应用，验证健康检查、登录、用户分页查询等核心端到端链路可正常协作。
/// </summary>
public sealed class ApiSmokeTests : IClassFixture<ApiSmokeTests.ApiFactory>
{
    /// <summary>
    /// 用于发起集成请求的 HTTP 客户端，已附加固定来源标识以区分限流来源。
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// 从测试应用工厂创建 HTTP 客户端，并添加固定的 <c>X-Forwarded-For</c> 请求头。
    /// </summary>
    public ApiSmokeTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Forwarded-For", "api-smoke-test");
    }

    /// <summary>
    /// 验证健康检查接口返回成功；管理员使用默认凭据登录后可获取非空访问令牌；携带该令牌访问用户分页接口应返回成功且至少包含两条用户记录。
    /// </summary>
    [Fact]
    public async Task Health_login_and_authenticated_user_list_should_work()
    {
        using var health = await _client.GetAsync("/api/v1/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        using var login = await _client.PostAsync(
            "/api/v1/auth/login",
            new StringContent(
                "{\"email\":\"admin@example.com\",\"password\":\"Admin@123\"}",
                Encoding.UTF8,
                "application/json"));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var accessToken = loginJson.RootElement.GetProperty("data").GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(accessToken));

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/users/paged?pageNumber=1&pageSize=10");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var users = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, users.StatusCode);
        using var usersJson = JsonDocument.Parse(await users.Content.ReadAsStringAsync());
        Assert.True(usersJson.RootElement.GetProperty("success").GetBoolean());
        Assert.True(usersJson.RootElement.GetProperty("data").GetProperty("items").GetArrayLength() >= 2);
    }

    /// <summary>
    /// 集成测试使用的应用工厂，接管数据库连接与数据保护密钥路径，并在释放时清理临时 SQLite 文件。
    /// </summary>
    public sealed class ApiFactory : WebApplicationFactory<Program>
    {
        /// <summary>
        /// 本工厂实例独占的临时 SQLite 数据库文件路径。
        /// </summary>
        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"chet-admin-api-{Guid.NewGuid():N}.db");

        /// <summary>
        /// 管理员访问令牌的缓存任务，用于在多个测试间复用同一次登录结果。
        /// </summary>
        private Task<string>? _adminTokenTask;

        /// <summary>
        /// 获取管理员访问令牌；首次调用时执行登录并缓存任务，后续并发调用复用同一已完成任务。
        /// </summary>
        public Task<string> GetAdminTokenAsync(HttpClient client)
        {
            var existing = Volatile.Read(ref _adminTokenTask);
            if (existing is not null)
            {
                return existing;
            }

            var created = LoginAsync(client);
            var winner = Interlocked.CompareExchange(ref _adminTokenTask, created, null);
            return winner ?? created;
        }

        /// <summary>
        /// 使用管理员默认凭据调用登录接口，确保响应成功并返回访问令牌。
        /// </summary>
        private static async Task<string> LoginAsync(HttpClient client)
        {
            using var response = await client.PostAsync(
                "/api/v1/auth/login",
                new StringContent(
                    "{\"email\":\"admin@example.com\",\"password\":\"Admin@123\"}",
                    Encoding.UTF8,
                    "application/json"));

            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
        }

        /// <summary>
        /// 将主机环境切换为 Testing，并把数据库连接字符串与数据保护密钥目录重定向到临时路径，避免污染开发环境数据。
        /// </summary>
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_databasePath}",
                    ["DataProtection:KeysPath"] = Path.Combine(Path.GetTempPath(), $"chet-admin-keys-{Guid.NewGuid():N}"),
                });
            });
        }

        /// <summary>
        /// 在释放主机后删除临时 SQLite 数据库及其 <c>-shm</c>、<c>-wal</c> 伴随文件，遇到文件占用时有限次重试。
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            foreach (var suffix in new[] { "", "-shm", "-wal" })
            {
                var filePath = _databasePath + suffix;
                for (var attempt = 0; attempt < 5; attempt++)
                {
                    try
                    {
                        File.Delete(filePath);
                        break;
                    }
                    catch (IOException)
                    {
                        if (attempt < 4)
                        {
                            Thread.Sleep(100);
                        }
                    }
                }
            }
        }
    }
}
