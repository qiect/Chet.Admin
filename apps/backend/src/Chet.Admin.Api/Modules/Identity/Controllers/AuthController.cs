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

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[SwaggerTag("用户认证相关的API接口：验证码、登录、刷新令牌、登出、密码和个人资料")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IUserService _userService;
    private readonly ILogger<AuthController> _logger;
    private readonly CaptchaService _captchaService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IOnlineUserService _onlineUserService;
    private readonly AppSettings _appSettings;
    private readonly IAuditLogService _auditLogService;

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

    [HttpGet("captcha")]
    [AllowAnonymous]
    public IActionResult GetCaptcha()
    {
        var (id, code) = _captchaService.Generate();
        var svg = GenerateCaptchaSvg(code);
        return Ok(ApiResponse.Ok(new CaptchaDto { Id = id, Svg = svg }, "Captcha generated successfully"));
    }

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

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenDto refreshTokenDto)
    {
        var token = await _authService.RefreshTokenAsync(refreshTokenDto);
        return Ok(ApiResponse.Ok(token, "Token refreshed successfully"));
    }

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

    [HttpGet("user-info")]
    [Authorize]
    public async Task<IActionResult> GetUserInfo()
    {
        var userId = GetUserId();
        var userInfo = await _authService.GetUserInfoAsync(userId);
        return Ok(ApiResponse.Ok(userInfo, "User info retrieved successfully"));
    }

    [HttpGet("profile")]
    [Authorize]
    public async Task<IActionResult> GetProfile()
    {
        var userId = GetUserId();
        var user = await _userService.GetUserByIdAsync(userId);
        return Ok(ApiResponse.Ok(user, "Profile retrieved successfully"));
    }

    [HttpPut("profile")]
    [Authorize]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
    {
        var userId = GetUserId();
        await _userService.UpdateProfileAsync(userId, dto.Name, dto.Avatar);
        return Ok(ApiResponse.Ok(null, "Profile updated successfully"));
    }

    [HttpPut("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
    {
        var userId = GetUserId();
        await _userService.ChangePasswordAsync(userId, dto.OldPassword, dto.NewPassword);
        return Ok(ApiResponse.Ok(null, "Password changed successfully"));
    }

    [HttpPut("force-change-password")]
    [Authorize]
    public async Task<IActionResult> ForceChangePassword([FromBody] ForceChangePasswordDto dto)
    {
        var userId = GetUserId();
        await _userService.ChangePasswordAsync(userId, dto.OldPassword, dto.NewPassword);
        return Ok(ApiResponse.Ok(null, "Password changed successfully"));
    }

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
