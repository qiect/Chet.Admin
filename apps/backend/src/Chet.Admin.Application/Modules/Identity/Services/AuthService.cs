using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Identity.Contracts;
using Chet.Admin.Application.Modules.Identity.Dtos;
using Chet.Admin.Domain.Identity;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Identity.Services;

public class AuthService : IAuthService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IJwtService _jwtService;
    private readonly IPasswordService _passwordService;
    private readonly ILogger<AuthService> _logger;
    private readonly AppSettings _appSettings;
    private readonly IRoleRepository _roleRepository;
    private readonly IMenuRepository _menuRepository;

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

    public async Task<JwtTokenDto> RefreshTokenAsync(RefreshTokenDto refreshTokenDto)
    {
        _logger.LogInformation("Refresh token attempt");

        return await _jwtService.RefreshTokenAsync(refreshTokenDto.AccessToken, refreshTokenDto.RefreshToken);
    }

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
