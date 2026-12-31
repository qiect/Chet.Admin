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
    /// <summary>
    /// 依次校验动作参数：若参数类型在依赖注入容器中注册了 <see cref="IValidator{T}"/>，则执行验证；
    /// 首个校验失败的参数会立即短路并返回 400 的统一验证错误响应。
    /// </summary>
    /// <param name="context">动作执行上下文，提供动作参数与服务解析入口。</param>
    /// <param name="next">调用下一个动作过滤器或动作方法的委托。</param>
    /// <returns>表示异步过滤过程的任务。</returns>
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
