using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Identity.Contracts;
using Chet.Admin.Application.Modules.Identity.Dtos;
using Chet.Admin.Domain.Identity;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Identity.Services;

/// <summary>
/// 认证服务实现，提供用户登录、令牌刷新与用户信息查询功能。
/// </summary>
public class AuthService : IAuthService
{
    /// <summary>
    /// 工作单元，用于访问用户仓储并控制事务
    /// </summary>
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>
    /// JWT 服务，用于签发访问令牌与刷新令牌
    /// </summary>
    private readonly IJwtService _jwtService;

    /// <summary>
    /// 密码服务，用于校验登录密码
    /// </summary>
    private readonly IPasswordService _passwordService;

    /// <summary>
    /// 日志记录器
    /// </summary>
    private readonly ILogger<AuthService> _logger;

    /// <summary>
    /// 应用配置，用于读取刷新令牌有效期
    /// </summary>
    private readonly AppSettings _appSettings;

    /// <summary>
    /// 角色仓储，用于查询用户角色
    /// </summary>
    private readonly IRoleRepository _roleRepository;

    /// <summary>
    /// 菜单仓储，用于查询用户权限编码
    /// </summary>
    private readonly IMenuRepository _menuRepository;

    /// <summary>
    /// 初始化认证服务
    /// </summary>
    /// <param name="unitOfWork">工作单元</param>
    /// <param name="jwtService">JWT 服务</param>
    /// <param name="passwordService">密码服务</param>
    /// <param name="logger">日志记录器</param>
    /// <param name="appSettings">应用配置</param>
    /// <param name="roleRepository">角色仓储</param>
    /// <param name="menuRepository">菜单仓储</param>
    public AuthService(
        IUnitOfWork unitOfWork,
        IJwtService jwtService,
        IPasswordService passwordService,
        ILogger<AuthService> logger,
        AppSettings appSettings,
        IRoleRepository roleRepository,
        IMenuRepository menuRepository)
    {
        _unitOfWork = unitOfWork;
        _jwtService = jwtService;
        _passwordService = passwordService;
        _logger = logger;
        _appSettings = appSettings;
        _roleRepository = roleRepository;
        _menuRepository = menuRepository;
    }

    /// <summary>
    /// 用户登录：校验邮箱与密码后签发访问令牌和刷新令牌，并将刷新令牌的摘要及过期时间保存到用户记录。
    /// </summary>
    /// <param name="loginDto">登录信息，包含邮箱和明文密码</param>
    /// <returns>包含访问令牌和刷新令牌的令牌对</returns>
    /// <exception cref="UnauthorizedAccessException">邮箱对应的用户不存在或密码校验失败时抛出</exception>
    /// <remarks>
    /// 令牌生成与刷新令牌持久化在同一数据库事务内完成，任一步骤失败都会回滚并重新抛出异常。
    /// 返回给客户端的刷新令牌为原文，数据库中仅保存其 SHA-256 摘要；有效期取自 Jwt:RefreshTokenExpirationDays，未配置时默认 7 天。
    /// </remarks>
    public async Task<JwtTokenDto> LoginAsync(LoginDto loginDto)
    {
        _logger.LogInformation("User login attempt: {Email}", loginDto.Email);

        var user = await _unitOfWork.Users.GetByEmailAsync(loginDto.Email);
        if (user == null || !_passwordService.Verify(loginDto.Password, user.PasswordHash))
        {
            _logger.LogWarning("Invalid login attempt: {Email}", loginDto.Email);
            throw new UnauthorizedAccessException("Invalid email or password");
        }

        using var transaction = await _unitOfWork.BeginTransactionAsync();

        try
        {
            var accessToken = await _jwtService.GenerateAccessTokenAsync(user);
            var refreshToken = _jwtService.GenerateRefreshToken();

            // 数据库仅保存刷新令牌摘要
            user.RefreshToken = TokenHashing.Hash(refreshToken);
            user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(_appSettings.Jwt?.RefreshTokenExpirationDays ?? 7);

            _unitOfWork.Users.Update(user);
            await _unitOfWork.CommitAsync();

            _logger.LogInformation("User login successful: {Email}", user.Email);

            return new JwtTokenDto
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Login failed for: {Email}", loginDto.Email);
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// 使用访问令牌和刷新令牌换取新的令牌对，具体校验与轮换逻辑委托给 JWT 服务。
    /// </summary>
    /// <param name="refreshTokenDto">刷新令牌请求，包含当前访问令牌和刷新令牌</param>
    /// <returns>新的访问令牌和刷新令牌</returns>
    /// <exception cref="UnauthorizedAccessException">令牌为空、访问令牌无效、刷新令牌不匹配或已过期时抛出</exception>
    /// <exception cref="InvalidOperationException">JWT 签名密钥未配置或长度不足时抛出</exception>
    public async Task<JwtTokenDto> RefreshTokenAsync(RefreshTokenDto refreshTokenDto)
    {
        _logger.LogInformation("Refresh token attempt");

        return await _jwtService.RefreshTokenAsync(refreshTokenDto.AccessToken, refreshTokenDto.RefreshToken);
    }

    /// <summary>
    /// 获取用户信息，包括用户基础资料、角色编码列表与权限编码列表。
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <returns>用户信息，包含角色编码与权限编码</returns>
    /// <exception cref="UnauthorizedAccessException">指定用户不存在时抛出</exception>
    public async Task<UserInfoDto> GetUserInfoAsync(int userId)
    {
        _logger.LogInformation("Get user info attempt: {UserId}", userId);

        var user = await _unitOfWork.Users.GetByIdAsync(userId);
        if (user == null)
        {
            _logger.LogWarning("User not found: {UserId}", userId);
            throw new UnauthorizedAccessException("User not found");
        }

        var roles = await _roleRepository.GetRolesByUserIdAsync(userId);
        var permissions = await _menuRepository.GetPermissionCodesByUserIdAsync(userId);

        return new UserInfoDto
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            DepartmentId = user.DepartmentId,
            Avatar = user.Avatar,
            Roles = roles.Select(r => r.Code).ToList(),
            Permissions = permissions,
        };
    }
}
