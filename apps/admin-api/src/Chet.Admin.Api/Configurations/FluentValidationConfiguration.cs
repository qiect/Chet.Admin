using Chet.Admin.Api.Responses;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Api.Configurations;

/// <summary>
/// FluentValidation 配置类：统一模型验证错误响应格式，验证器由 Application 程序集注册。
/// </summary>
public static class FluentValidationConfiguration
{
    /// <summary>
    /// 配置模型验证失败时的响应行为，将 <c>ModelState</c> 中的错误按字段聚合为统一格式的 400 JSON 响应。
    /// </summary>
    /// <param name="services">依赖注入服务集合。</param>
    public static void ConfigureFluentValidation(this IServiceCollection services)
    {
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(e => e.Value?.Errors.Count > 0)
                    .ToDictionary(
                        e => e.Key,
                        e => e.Value!.Errors.Select(err => err.ErrorMessage).ToArray()
                    );

                var response = new ValidationErrorResponse
                {
                    StatusCode = 400,
                    Success = false,
                    Message = "Validation failed",
                    Errors = errors,
                    Timestamp = DateTime.UtcNow
                };

                return new BadRequestObjectResult(response)
                {
                    ContentTypes = { "application/json" }
                };
            };
        });
    }
}
