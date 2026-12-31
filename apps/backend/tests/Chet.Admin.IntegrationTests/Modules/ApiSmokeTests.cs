using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Chet.Admin.IntegrationTests.Modules;
public sealed class ApiSmokeTests : IClassFixture<ApiSmokeTests.ApiFactory>
{
    private readonly HttpClient _client;

    public ApiSmokeTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Forwarded-For", "api-smoke-test");
    }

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

    public sealed class ApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"chet-admin-api-{Guid.NewGuid():N}.db");
        private Task<string>? _adminTokenTask;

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
