using Chet.Admin.Api.Responses;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Chet.Admin.Api.Filters;

/// <summary>
/// 通过 FluentValidation 校验动作参数，替代已停止维护的 FluentValidation.AspNetCore 自动验证。
/// </summary>
public sealed class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            if (result.IsValid)
            {
                continue;
            }

            var errors = result.Errors
                .GroupBy(failure => failure.PropertyName)
                .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).ToArray());

            context.Result = new BadRequestObjectResult(new ValidationErrorResponse
            {
                StatusCode = 400,
                Success = false,
                Message = "Validation failed",
                Errors = errors,
                Timestamp = DateTime.UtcNow
            })
            {
                ContentTypes = { "application/json" }
            };
            return;
        }

        await next();
    }
}
