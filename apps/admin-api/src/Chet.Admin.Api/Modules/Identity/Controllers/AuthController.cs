using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Chet.Admin.Api.Responses;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Audit.Contracts;
using Chet.Admin.Application.Modules.Audit.Dtos;
using Chet.Admin.Application.Modules.Identity.Contracts;
using Chet.Admin.Application.Modules.Identity.Dtos;
using Chet.Admin.Application.Modules.Identity.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace Chet.Admin.Api.Controllers;

/// <summary>
/// 认证控制器（Auth Controller）
/// </summary>
/// <remarks>
/// 提供用户认证与个人中心相关的接口，包括图形验证码、登录、刷新令牌、登出、用户信息、个人资料以及密码修改。
/// 其中验证码与登录、刷新令牌端点允许匿名访问，其余端点均需要携带有效的JWT访问令牌。
/// 
/// 登录端点内置失败计数与账户锁定策略：连续失败达到配置阈值后按配置时长锁定账户，
/// 且对锁定账户与密码错误返回一致的错误提示，避免泄露账号状态。
/// 
/// 响应格式：所有响应都遵循统一的API响应包装格式（ApiResponse）。
/// </remarks>
[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[SwaggerTag("用户认证相关的API接口：验证码、登录、刷新令牌、登出、密码和个人资料")]
public class AuthController : ControllerBase
{
    /// <summary>
    /// 认证服务，负责登录凭证校验、令牌签发与用户信息组装
    /// </summary>
    private readonly IAuthService _authService;

    /// <summary>
    /// 用户服务，负责个人资料更新与密码修改等用户业务
    /// </summary>
    private readonly IUserService _userService;

    /// <summary>
    /// 日志记录器，用于记录登录失败、账户锁定等安全相关事件
    /// </summary>
    private readonly ILogger<AuthController> _logger;

    /// <summary>
    /// 图形验证码服务，负责验证码的生成与校验
    /// </summary>
    private readonly CaptchaService _captchaService;

    /// <summary>
    /// 工作单元，用于在登录、登出流程中读写用户实体并提交事务
    /// </summary>
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>
    /// 在线用户服务，用于维护用户的在线状态
    /// </summary>
    private readonly IOnlineUserService _onlineUserService;

    /// <summary>
    /// 应用配置，提供验证码开关、登录锁定与密码策略等运行时参数
    /// </summary>
    private readonly AppSettings _appSettings;

    /// <summary>
    /// 操作日志服务，用于记录登录成功与登录失败等审计事件
    /// </summary>
    private readonly IAuditLogService _auditLogService;

    /// <summary>
    /// 初始化认证控制器的新实例
    /// </summary>
    /// <param name="authService">认证服务</param>
    /// <param name="userService">用户服务</param>
    /// <param name="logger">日志记录器</param>
    /// <param name="captchaService">图形验证码服务</param>
    /// <param name="unitOfWork">工作单元</param>
    /// <param name="onlineUserService">在线用户服务</param>
    /// <param name="appSettings">应用配置</param>
    /// <param name="auditLogService">操作日志服务</param>
    public AuthController(
        IAuthService authService,
        IUserService userService,
        ILogger<AuthController> logger,
        CaptchaService captchaService,
        IUnitOfWork unitOfWork,
        IOnlineUserService onlineUserService,
        AppSettings appSettings,
        IAuditLogService auditLogService)
    {
        _authService = authService;
        _userService = userService;
        _logger = logger;
        _captchaService = captchaService;
        _unitOfWork = unitOfWork;
        _onlineUserService = onlineUserService;
        _appSettings = appSettings;
        _auditLogService = auditLogService;
    }

    /// <summary>
    /// 生成图形验证码
    /// </summary>
    /// <remarks>
    /// 生成一组验证码并渲染为SVG图像，同时返回验证码唯一标识（Id）。
    /// 客户端需在登录请求中同时提交 Id 与用户输入的验证码文本。
    /// 该端点允许匿名访问。
    /// </remarks>
    /// <returns>200 返回包含验证码标识与SVG图像的响应</returns>
    [HttpGet("captcha")]
    [AllowAnonymous]
    public IActionResult GetCaptcha()
    {
        var (id, code) = _captchaService.Generate();
        var svg = GenerateCaptchaSvg(code);
        return Ok(ApiResponse.Ok(new CaptchaDto { Id = id, Svg = svg }, "Captcha generated successfully"));
    }

    /// <summary>
    /// 用户登录并签发访问令牌与刷新令牌
    /// </summary>
    /// <remarks>
    /// 处理流程：
    /// 1. 若配置开启验证码，则先校验验证码，失败直接返回业务错误；
    /// 2. 若账户处于锁定状态且锁定尚未到期，返回与密码错误一致的错误提示；
    /// 3. 校验通过后重置失败计数、记录在线状态与登录成功审计日志；
    /// 4. 校验失败时累加失败次数，达到阈值后按配置时长锁定账户，并记录登录失败审计日志。
    /// 
    /// 说明：所有业务错误均以 HTTP 200 返回，具体状态由响应体中的 statusCode 体现，便于前端统一处理。
    /// </remarks>
    /// <param name="loginDto">登录请求数据，包含邮箱、密码以及可选的验证码信息</param>
    /// <returns>登录成功返回令牌与是否需要修改密码等标志；凭据无效或验证码错误时返回业务错误响应</returns>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginDto loginDto)
    {
        var lockout = _appSettings.LoginLockout ?? new LoginLockoutSettings();
        var maxFailCount = Math.Max(1, lockout.MaxFailCount);
        var lockMinutes = Math.Max(1, lockout.LockMinutes);

        if (_appSettings.Captcha?.Enabled == true
            && !_captchaService.Validate(loginDto.CaptchaId, loginDto.CaptchaCode))
        {
            return Ok(ApiResponse.Error("验证码错误或已过期", StatusCodes.Status400BadRequest));
        }

        var user = await _unitOfWork.Users.GetByEmailAsync(loginDto.Email);

        if (user != null && user.LockedUntil.HasValue)
        {
            if (user.LockedUntil.Value > DateTime.UtcNow)
            {
                // 与密码错误返回一致的提示，避免泄露账号是否存在及锁定状态
                return Ok(ApiResponse.Error("邮箱或密码错误", StatusCodes.Status400BadRequest));
            }

            user.LoginFailCount = 0;
            user.LockedUntil = null;
            _unitOfWork.Users.Update(user);
            await _unitOfWork.SaveChangesAsync();
        }

        try
        {
            var token = await _authService.LoginAsync(loginDto);

            if (user != null)
            {
                user.LoginFailCount = 0;
                user.LockedUntil = null;
                _unitOfWork.Users.Update(user);
                await _unitOfWork.SaveChangesAsync();

                var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
                _onlineUserService.UserOnline(user.Id, user.Name, clientIp);

                await _auditLogService.LogAsync(new AuditLogDto
                {
                    UserId = user.Id,
                    UserName = user.Name,
                    Action = "Login",
                    Module = "Auth",
                    Description = "用户登录",
                    HttpMethod = "POST",
                    RequestPath = "/api/v1/auth/login",
                    StatusCode = StatusCodes.Status200OK,
                    ClientIp = clientIp,
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    OperatedAt = DateTime.UtcNow,
                });
            }

            var mustChangePassword = IsPasswordChangeRequired(user);

            if (user != null && !user.PasswordChangedAt.HasValue)
            {
                user.PasswordChangedAt = user.UpdatedAt != default ? user.UpdatedAt : user.CreatedAt;
                _unitOfWork.Users.Update(user);
                await _unitOfWork.SaveChangesAsync();
            }

            return Ok(ApiResponse.Ok(new LoginResponseDto
            {
                AccessToken = token.AccessToken,
                RefreshToken = token.RefreshToken,
                RequireCaptcha = _appSettings.Captcha?.Enabled == true,
                MustChangePassword = mustChangePassword
            }, "Login successful"));
        }
        catch (UnauthorizedAccessException)
        {
            var accountLocked = false;
            if (user != null)
            {
                user.LoginFailCount++;
                if (user.LoginFailCount >= maxFailCount)
                {
                    user.LockedUntil = DateTime.UtcNow.AddMinutes(lockMinutes);
                    accountLocked = true;
                    _logger.LogWarning("Account locked for user: {Email} until {LockedUntil}", user.Email, user.LockedUntil);
                }

                _unitOfWork.Users.Update(user);
                await _unitOfWork.SaveChangesAsync();
            }

            await _auditLogService.LogAsync(new AuditLogDto
            {
                UserId = user?.Id ?? 0,
                UserName = user?.Name ?? loginDto.Email,
                Action = "LoginFailed",
                Module = "Auth",
                Description = accountLocked ? "登录失败，账号已锁定" : "登录失败",
                HttpMethod = "POST",
                RequestPath = "/api/v1/auth/login",
                StatusCode = StatusCodes.Status401Unauthorized,
                ClientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
                UserAgent = Request.Headers.UserAgent.ToString(),
                OperatedAt = DateTime.UtcNow,
            });

            return Ok(ApiResponse.Error("邮箱或密码错误", StatusCodes.Status400BadRequest));
        }
    }

    /// <summary>
    /// 使用刷新令牌换取新的访问令牌
    /// </summary>
    /// <remarks>
    /// 校验刷新令牌的有效性与过期时间，成功后返回新的令牌对。该端点允许匿名访问。
    /// </remarks>
    /// <param name="refreshTokenDto">包含刷新令牌的请求数据</param>
    /// <returns>200 返回新的访问令牌与刷新令牌</returns>
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenDto refreshTokenDto)
    {
        var token = await _authService.RefreshTokenAsync(refreshTokenDto);
        return Ok(ApiResponse.Ok(token, "Token refreshed successfully"));
    }

    /// <summary>
    /// 退出当前登录用户
    /// </summary>
    /// <remarks>
    /// 清除用户的刷新令牌与过期时间，并递增令牌版本号使已签发的令牌失效，同时将该用户标记为离线。
    /// </remarks>
    /// <returns>200 返回登出结果</returns>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        var userId = GetUserId();
        var user = await _unitOfWork.Users.GetByIdAsync(userId);
        if (user != null)
        {
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
            user.TokenVersion++;
            _unitOfWork.Users.Update(user);
            await _unitOfWork.SaveChangesAsync();
        }

        _onlineUserService.UserOffline(userId);
        return Ok(ApiResponse.Ok(null, "Logout successful"));
    }

    /// <summary>
    /// 获取当前登录用户的身份与权限信息
    /// </summary>
    /// <remarks>
    /// 返回用户基础信息、角色与权限集合，供前端初始化菜单和按钮权限使用。
    /// </remarks>
    /// <returns>200 返回当前用户的身份信息</returns>
    [HttpGet("user-info")]
    [Authorize]
    public async Task<IActionResult> GetUserInfo()
    {
        var userId = GetUserId();
        var userInfo = await _authService.GetUserInfoAsync(userId);
        return Ok(ApiResponse.Ok(userInfo, "User info retrieved successfully"));
    }

    /// <summary>
    /// 获取当前登录用户的个人资料
    /// </summary>
    /// <returns>200 返回当前用户的个人资料信息</returns>
    [HttpGet("profile")]
    [Authorize]
    public async Task<IActionResult> GetProfile()
    {
        var userId = GetUserId();
        var user = await _userService.GetUserByIdAsync(userId);
        return Ok(ApiResponse.Ok(user, "Profile retrieved successfully"));
    }

    /// <summary>
    /// 更新当前登录用户的个人资料
    /// </summary>
    /// <param name="dto">个人资料更新数据，包含姓名与头像</param>
    /// <returns>200 返回更新结果</returns>
    [HttpPut("profile")]
    [Authorize]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
    {
        var userId = GetUserId();
        await _userService.UpdateProfileAsync(userId, dto.Name, dto.Avatar);
        return Ok(ApiResponse.Ok(null, "Profile updated successfully"));
    }

    /// <summary>
    /// 修改当前登录用户的密码
    /// </summary>
    /// <remarks>
    /// 需校验原密码是否正确，校验通过后更新为新密码。
    /// </remarks>
    /// <param name="dto">密码修改数据，包含原密码与新密码</param>
    /// <returns>200 返回修改结果</returns>
    [HttpPut("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
    {
        var userId = GetUserId();
        await _userService.ChangePasswordAsync(userId, dto.OldPassword, dto.NewPassword);
        return Ok(ApiResponse.Ok(null, "Password changed successfully"));
    }

    /// <summary>
    /// 强制修改当前登录用户的密码
    /// </summary>
    /// <remarks>
    /// 用于登录响应提示必须修改密码（MustChangePassword）的场景，复用密码修改逻辑完成更新。
    /// </remarks>
    /// <param name="dto">强制改密数据，包含原密码与新密码</param>
    /// <returns>200 返回修改结果</returns>
    [HttpPut("force-change-password")]
    [Authorize]
    public async Task<IActionResult> ForceChangePassword([FromBody] ForceChangePasswordDto dto)
    {
        var userId = GetUserId();
        await _userService.ChangePasswordAsync(userId, dto.OldPassword, dto.NewPassword);
        return Ok(ApiResponse.Ok(null, "Password changed successfully"));
    }

    /// <summary>
    /// 判断指定用户登录后是否需要修改密码
    /// </summary>
    /// <remarks>
    /// 满足以下任一条件时返回 true：用户被标记为必须改密；或启用密码有效期策略且密码最后修改时间距今已超过有效期。
    /// 用户为 null 或未设置密码修改时间时视为无需强制改密。
    /// </remarks>
    /// <param name="user">待判断的用户实体，允许为 null</param>
    /// <returns>需要修改密码返回 true，否则返回 false</returns>
    private bool IsPasswordChangeRequired(Domain.Identity.UserEntity? user)
    {
        if (user == null)
        {
            return false;
        }

        if (user.MustChangePassword)
        {
            return true;
        }

        var policy = _appSettings.PasswordPolicy;
        if (policy?.ExpirationDays > 0 && user.PasswordChangedAt.HasValue)
        {
            return (DateTime.UtcNow - user.PasswordChangedAt.Value).TotalDays > policy.ExpirationDays;
        }

        return false;
    }

    /// <summary>
    /// 从当前请求的JWT Claims中解析用户ID
    /// </summary>
    /// <remarks>
    /// 优先读取 NameIdentifier 声明，若不存在则回退读取 JWT 的 sub 声明。
    /// </remarks>
    /// <returns>解析得到的用户ID</returns>
    /// <exception cref="UnauthorizedAccessException">声明缺失或声明值无法解析为整数时抛出</exception>
    private int GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)
                    ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub);
        if (claim == null || !int.TryParse(claim.Value, out var userId))
        {
            throw new UnauthorizedAccessException();
        }

        return userId;
    }

    /// <summary>
    /// 根据验证码文本生成SVG格式的验证码图像
    /// </summary>
    /// <remarks>
    /// 图像固定为 120x40，包含干扰线段及带随机偏移、旋转与深色填充的字符，降低自动识别难度。
    /// </remarks>
    /// <param name="code">验证码文本</param>
    /// <returns>SVG 字符串</returns>
    private static string GenerateCaptchaSvg(string code)
    {
        const int width = 120;
        const int height = 40;

        var sb = new StringBuilder();
        sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}'>");
        sb.Append($"<rect width='{width}' height='{height}' fill='#f0f0f0' rx='4'/>");

        for (var i = 0; i < 3; i++)
        {
            var x1 = RandomNumberGenerator.GetInt32(width);
            var y1 = RandomNumberGenerator.GetInt32(height);
            var x2 = RandomNumberGenerator.GetInt32(width);
            var y2 = RandomNumberGenerator.GetInt32(height);
            sb.Append($"<line x1='{x1}' y1='{y1}' x2='{x2}' y2='{y2}' stroke='#ccc' stroke-width='1'/>");
        }

        for (var i = 0; i < code.Length; i++)
        {
            var x = 15 + i * 25;
            var y = 25 + RandomNumberGenerator.GetInt32(-5, 6);
            var rotate = RandomNumberGenerator.GetInt32(-15, 16);
            var color = $"#{RandomNumberGenerator.GetInt32(0, 128):X2}{RandomNumberGenerator.GetInt32(0, 128):X2}{RandomNumberGenerator.GetInt32(0, 128):X2}";
            sb.Append($"<text x='{x}' y='{y}' font-size='22' font-weight='bold' fill='{color}' transform='rotate({rotate},{x},{y})' font-family='monospace'>{code[i]}</text>");
        }

        sb.Append("</svg>");
        return sb.ToString();
    }
}
