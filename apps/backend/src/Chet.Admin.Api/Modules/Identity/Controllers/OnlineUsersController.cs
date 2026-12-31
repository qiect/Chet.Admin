using Chet.Admin.Api.Responses;
using Chet.Admin.Api.Authorization;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Identity.Contracts;
using Chet.Admin.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace Chet.Admin.Api.Controllers;

/// <summary>
/// 在线用户控制器
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[SwaggerTag("在线用户管理")]
public class OnlineUsersController : ControllerBase
{
    /// <summary>
    /// 在线用户服务，维护在线用户列表并提供强制下线能力
    /// </summary>
    private readonly IOnlineUserService _onlineUserService;

    /// <summary>
    /// 工作单元，用于在强制下线时清除用户的刷新令牌
    /// </summary>
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>
    /// 日志记录器，用于记录强制下线等操作信息
    /// </summary>
    private readonly ILogger<OnlineUsersController> _logger;

    /// <summary>
    /// 初始化在线用户控制器的新实例
    /// </summary>
    /// <param name="onlineUserService">在线用户服务接口</param>
    /// <param name="unitOfWork">工作单元，用于数据持久化操作</param>
    /// <param name="logger">日志记录器</param>
    public OnlineUsersController(
        IOnlineUserService onlineUserService,
        IUnitOfWork unitOfWork,
        ILogger<OnlineUsersController> logger)
    {
        _onlineUserService = onlineUserService;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    /// <summary>
    /// 获取所有在线用户列表
    /// </summary>
    /// <returns>在线用户列表</returns>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [RequirePermission("system:online:list")]
    public IActionResult GetOnlineUsers()
    {
        var users = _onlineUserService.GetOnlineUsers();
        return Ok(ApiResponse.Ok(users, "Online users retrieved successfully"));
    }

    /// <summary>
    /// 强制指定用户下线
    /// </summary>
    /// <remarks>
    /// 执行以下操作使指定用户立即下线：
    /// 1. 从在线用户列表中移除
    /// 2. 将用户加入令牌黑名单，使其已签发的JWT立即失效
    /// 3. 清除数据库中用户的RefreshToken，防止通过刷新令牌获取新令牌
    /// 用户需要重新登录才能获得新的有效令牌。
    /// </remarks>
    /// <param name="userId">用户ID</param>
    /// <returns>强制下线结果</returns>
    [HttpDelete("{userId}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [RequirePermission("system:online:force-offline")]
    public async Task<IActionResult> ForceOffline(int userId)
    {
        // 1. 加入令牌黑名单并移除在线记录（使已签发的JWT立即失效）
        _onlineUserService.ForceOffline(userId);

        // 2. 清除用户的RefreshToken，防止通过刷新令牌获取新令牌
        var user = await _unitOfWork.Users.GetByIdAsync(userId);
        if (user != null)
        {
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
            _unitOfWork.Users.Update(user);
            user.TokenVersion++;
            await _unitOfWork.SaveChangesAsync();
            _logger.LogInformation("RefreshToken cleared for forced-offline user {UserId}", userId);
        }

        return Ok(ApiResponse.Ok(null, "User forced offline successfully"));
    }
}
