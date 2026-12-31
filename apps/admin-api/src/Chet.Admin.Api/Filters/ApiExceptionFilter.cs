using Chet.Admin.Api.Responses;
using Chet.Admin.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Chet.Admin.Api.Filters;

/// <summary>
/// 全局 API 异常过滤器：将常见的业务异常转换为统一格式的 <see cref="ApiResponse"/> 错误响应。
/// </summary>
/// <remarks>
/// 仅处理 <see cref="BadRequestException"/>（400）、<see cref="NotFoundException"/>（404）与
/// <see cref="UnauthorizedAccessException"/>（401）；其他异常保持未处理状态，交由后续异常处理机制处理。
/// </remarks>
public class ApiExceptionFilter : IExceptionFilter
{
    /// <summary>
    /// 在动作执行抛出异常时进行拦截，将已知业务异常映射为对应状态码的错误响应并标记为已处理。
    /// </summary>
    /// <param name="context">异常上下文，提供异常信息及执行结果。</param>
    public void OnException(ExceptionContext context)
    {
        var exception = context.Exception;
        var result = exception switch
        {
            BadRequestException => new ObjectResult(ApiResponse.Error(exception.Message, 400))
            {
                StatusCode = 400,
            },
            NotFoundException => new ObjectResult(ApiResponse.Error(exception.Message, 404))
            {
                StatusCode = 404,
            },
            UnauthorizedAccessException => new ObjectResult(ApiResponse.Error(exception.Message, 401))
            {
                StatusCode = 401,
            },
            _ => null,
        };

        if (result != null)
        {
            context.Result = result;
            context.ExceptionHandled = true;
        }
    }
}
