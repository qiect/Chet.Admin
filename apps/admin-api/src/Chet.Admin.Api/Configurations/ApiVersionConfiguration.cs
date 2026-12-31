using Asp.Versioning;

namespace Chet.Admin.Api.Configurations;

/// <summary>
/// API 版本控制配置：默认 v1.0，支持 URL 段、请求头与查询参数三种识别方式。
/// </summary>
public static class ApiVersionConfiguration
{
    /// <summary>
    /// 注册 API 版本控制服务：未指定版本时默认使用 v1.0，响应中回传受支持的版本信息，
    /// 并同时从 URL 路径段、<c>X-API-Version</c> 请求头及 <c>api-version</c> 查询参数识别版本。
    /// </summary>
    /// <param name="services">依赖注入服务集合。</param>
    public static void ConfigureApiVersioning(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
            options.ApiVersionReader = ApiVersionReader.Combine(
                new UrlSegmentApiVersionReader(),
                new HeaderApiVersionReader("X-API-Version"),
                new QueryStringApiVersionReader("api-version")
            );
        }).AddApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
            options.SubstituteApiVersionInUrl = true;
        });
    }
}
