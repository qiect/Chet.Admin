using Chet.Admin.Api.Responses;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Api.Configurations;

/// <summary>
/// FluentValidation 配置类：统一模型验证错误响应格式，验证器由 Application 程序集注册。
/// </summary>
public static class FluentValidationConfiguration
{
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
