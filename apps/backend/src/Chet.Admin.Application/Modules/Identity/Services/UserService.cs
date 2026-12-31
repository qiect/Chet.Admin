using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Common.Caching;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Identity.Contracts;
using Chet.Admin.Application.Modules.Identity.Dtos;
using Chet.Admin.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Identity.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheService _cacheService;
    private readonly IPasswordService _passwordService;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ICacheService cacheService,
        IPasswordService passwordService,
        IDataScopeService dataScopeService,
        IMapper mapper,
        ICurrentUser currentUser,
        ILogger<UserService> logger)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _cacheService = cacheService;
        _passwordService = passwordService;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<UserDto> GetUserByIdAsync(int id)
    {
        _logger.LogInformation("Getting user by id: {Id}", id);

        var (scope, currentUserId) = await ResolveScopeAsync();
        var cacheKey = CacheKeys.Users.ById(id);

        var dto = await _cacheService.GetOrCreateAsync(cacheKey, async () =>
        {
            var user = await _userRepository.GetByIdAsync(id);
            if (user == null)
            {
                throw new NotFoundException(nameof(UserEntity), id);
            }

            return _mapper.Map<UserDto>(user);
        }, CacheKeys.Expiry.Medium);

        EnsureInScope(scope, currentUserId, dto.Id, dto.DepartmentId);
        return dto;
    }

    public async Task<IEnumerable<UserDto>> GetAllUsersAsync()
    {
        _logger.LogInformation("Getting all users");

        var (scope, currentUserId) = await ResolveScopeAsync();
        var cacheKey = CacheKeys.Users.All();

        var users = await _cacheService.GetOrCreateAsync(cacheKey, async () =>
        {
            var allUsers = await _userRepository.GetAllAsync();
            return _mapper.Map<IEnumerable<UserDto>>(allUsers);
        }, CacheKeys.Expiry.Medium);

        if (scope.IsAll)
        {
            return users;
        }

        return users.Where(user => scope.IncludeSelf && user.Id == currentUserId
            || (user.DepartmentId.HasValue && scope.DepartmentIds.Contains(user.DepartmentId.Value)));
    }

    public async Task<PagedResult<UserDto>> GetPagedUsersAsync(PagedRequest request)
    {
        _logger.LogInformation("Getting paged users: Page {PageNumber}, Size {PageSize}", request.PageNumber, request.PageSize);

        request.Normalize();
        var (scope, currentUserId) = await ResolveScopeAsync();
        var dbContext = _unitOfWork.DbContext;

        var query = dbContext.Users.AsNoTracking()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(u => u.Name.Contains(keyword) || u.Email.Contains(keyword));
        }

        if (!scope.IsAll)
        {
            var departmentIds = scope.DepartmentIds.ToList();
            query = query.Where(u =>
                (scope.IncludeSelf && u.Id == currentUserId)
                || (u.DepartmentId.HasValue && departmentIds.Contains(u.DepartmentId.Value)));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(u => u.Id)
            .Skip(request.Skip)
            .Take(request.PageSize)
            .ToListAsync();

        var userDtos = _mapper.Map<List<UserDto>>(items);
        return new PagedResult<UserDto>(userDtos, request.PageNumber, request.PageSize, totalCount);
    }

    public async Task<UserDto> CreateUserAsync(UserCreateDto userCreateDto)
    {
        _logger.LogInformation("Creating user: {Email}", userCreateDto.Email);

        var (scope, currentUserId) = await ResolveScopeAsync();
        EnsureDepartmentInScope(scope, currentUserId, userCreateDto.DepartmentId);
        _passwordService.Validate(userCreateDto.Password);

        var user = _mapper.Map<UserEntity>(userCreateDto);
        user.PasswordHash = _passwordService.Hash(userCreateDto.Password);
        user.PasswordChangedAt = DateTime.UtcNow;
        user.MustChangePassword = true;

        if (userCreateDto.DepartmentId.HasValue)
        {
            user.DepartmentId = userCreateDto.DepartmentId;
        }

        await _userRepository.AddAsync(user);
        await _userRepository.SaveChangesAsync();

        if (userCreateDto.RoleIds is { Count: > 0 })
        {
            var dbContext = _unitOfWork.DbContext;
            foreach (var roleId in userCreateDto.RoleIds)
            {
                await dbContext.UserRoles.AddAsync(new UserRoleEntity { UserId = user.Id, RoleId = roleId });
            }

            await _unitOfWork.SaveChangesAsync();
        }

        await _cacheService.RemoveByPatternAsync(CacheKeys.Users.Pattern);

        return _mapper.Map<UserDto>(user);
    }

    public async Task UpdateUserAsync(int id, UserUpdateDto userUpdateDto)
    {
        _logger.LogInformation("Updating user: {Id}", id);

        var (scope, currentUserId) = await ResolveScopeAsync();
        var user = await _userRepository.GetByIdAsync(id);
        if (user == null)
        {
            throw new NotFoundException(nameof(UserEntity), id);
        }

        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);

        if (!string.IsNullOrWhiteSpace(userUpdateDto.Name))
        {
            user.Name = userUpdateDto.Name;
        }

        if (!string.IsNullOrWhiteSpace(userUpdateDto.Email))
        {
            var email = userUpdateDto.Email.Trim();
            if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                var existingEmailUser = await _userRepository.GetByEmailAsync(email);
                if (existingEmailUser != null && existingEmailUser.Id != id)
                {
                    throw new BadRequestException("邮箱已被其他用户使用");
                }
            }
        }

        if (userUpdateDto.DepartmentId.HasValue)
        {
            EnsureDepartmentInScope(scope, currentUserId, userUpdateDto.DepartmentId);
        }

        _mapper.Map(userUpdateDto, user);

        if (!string.IsNullOrWhiteSpace(userUpdateDto.Password))
        {
            _passwordService.Validate(userUpdateDto.Password);
            user.PasswordHash = _passwordService.Hash(userUpdateDto.Password);
            user.PasswordChangedAt = DateTime.UtcNow;
            user.MustChangePassword = true;
            user.TokenVersion++;
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
        }

        if (userUpdateDto.DepartmentId.HasValue)
        {
            user.DepartmentId = userUpdateDto.DepartmentId;
        }

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        if (userUpdateDto.RoleIds != null)
        {
            var dbContext = _unitOfWork.DbContext;

            var existing = await dbContext.UserRoles.Where(ur => ur.UserId == id).ToListAsync();
            dbContext.UserRoles.RemoveRange(existing);

            foreach (var roleId in userUpdateDto.RoleIds)
            {
                await dbContext.UserRoles.AddAsync(new UserRoleEntity { UserId = id, RoleId = roleId });
            }

            user.TokenVersion++;
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
            _userRepository.Update(user);
            await _unitOfWork.SaveChangesAsync();
        }

        await InvalidateUserCacheAsync(id);
    }

    public async Task DeleteUserAsync(int id)
    {
        _logger.LogInformation("Deleting user: {Id}", id);

        var (scope, currentUserId) = await ResolveScopeAsync();
        var user = await _userRepository.GetByIdAsync(id);
        if (user == null)
        {
            throw new NotFoundException(nameof(UserEntity), id);
        }

        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);

        if (id == currentUserId)
        {
            throw new BadRequestException("不能删除当前登录用户");
        }

        _userRepository.Delete(user);
        await _userRepository.SaveChangesAsync();

        await InvalidateUserCacheAsync(id);
    }

    public async Task UnlockUserAsync(int id)
    {
        var (scope, currentUserId) = await ResolveScopeAsync();
        var user = await _userRepository.GetByIdAsync(id)
            ?? throw new NotFoundException(nameof(UserEntity), id);
        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);

        user.LoginFailCount = 0;
        user.LockedUntil = null;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();
        await InvalidateUserCacheAsync(id);
    }

    public async Task AssignRolesAsync(int userId, List<int> roleIds)
    {
        _logger.LogInformation("Assigning roles to user: {UserId}", userId);

        var (scope, currentUserId) = await ResolveScopeAsync();
        var user = await _userRepository.GetByIdAsync(userId)
            ?? throw new NotFoundException(nameof(UserEntity), userId);
        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);

        var dbContext = _unitOfWork.DbContext;
        var existing = await dbContext.UserRoles.Where(ur => ur.UserId == userId).ToListAsync();
        dbContext.UserRoles.RemoveRange(existing);

        foreach (var roleId in roleIds)
        {
            await dbContext.UserRoles.AddAsync(new UserRoleEntity { UserId = userId, RoleId = roleId });
        }

        user.TokenVersion++;
        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync();

        await InvalidateUserCacheAsync(userId);
    }

    public async Task<UserDto> CreateUserWithRolesAsync(UserCreateDto dto, List<int> roleIds)
    {
        _logger.LogInformation("Creating user with roles: {Email}", dto.Email);

        var (scope, currentUserId) = await ResolveScopeAsync();
        EnsureDepartmentInScope(scope, currentUserId, dto.DepartmentId);
        _passwordService.Validate(dto.Password);

        var user = _mapper.Map<UserEntity>(dto);
        user.PasswordHash = _passwordService.Hash(dto.Password);
        user.PasswordChangedAt = DateTime.UtcNow;
        user.MustChangePassword = true;

        await _userRepository.AddAsync(user);
        await _userRepository.SaveChangesAsync();

        if (roleIds is { Count: > 0 })
        {
            var dbContext = _unitOfWork.DbContext;
            foreach (var roleId in roleIds)
            {
                await dbContext.UserRoles.AddAsync(new UserRoleEntity { UserId = user.Id, RoleId = roleId });
            }

            await _unitOfWork.SaveChangesAsync();
        }

        await _cacheService.RemoveByPatternAsync(CacheKeys.Users.Pattern);

        return _mapper.Map<UserDto>(user);
    }

    public async Task ChangePasswordAsync(int userId, string oldPassword, string newPassword)
    {
        _logger.LogInformation("Changing password for user: {UserId}", userId);

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
        {
            throw new NotFoundException(nameof(UserEntity), userId);
        }

        if (!_passwordService.Verify(oldPassword, user.PasswordHash))
        {
            throw new BadRequestException("旧密码不正确");
        }

        if (string.Equals(oldPassword, newPassword, StringComparison.Ordinal))
        {
            throw new BadRequestException("新密码不能与旧密码相同");
        }

        _passwordService.Validate(newPassword);

        user.PasswordHash = _passwordService.Hash(newPassword);
        user.PasswordChangedAt = DateTime.UtcNow;
        user.MustChangePassword = false;
        user.TokenVersion++;
        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        await InvalidateUserCacheAsync(userId);
    }

    public async Task UpdateProfileAsync(int userId, string? name, string? avatar)
    {
        _logger.LogInformation("Updating profile for user: {UserId}", userId);

        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null)
        {
            throw new NotFoundException(nameof(UserEntity), userId);
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            user.Name = name;
        }

        if (avatar != null)
        {
            user.Avatar = avatar;
        }

        _userRepository.Update(user);
        await _userRepository.SaveChangesAsync();

        await InvalidateUserCacheAsync(userId);
    }

    private async Task<(DataScopeFilter Scope, int CurrentUserId)> ResolveScopeAsync()
    {
        var currentUserId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");
        var scope = await _dataScopeService.ResolveAsync(currentUserId);
        return (scope, currentUserId);
    }

    private void EnsureInScope(DataScopeFilter scope, int currentUserId, int targetUserId, int? targetDepartmentId)
    {
        if (scope.IsAll)
        {
            return;
        }

        if (scope.IncludeSelf && targetUserId == currentUserId)
        {
            return;
        }

        if (targetDepartmentId.HasValue && scope.DepartmentIds.Contains(targetDepartmentId.Value))
        {
            return;
        }

        throw new NotFoundException(nameof(UserEntity), targetUserId);
    }

    private void EnsureDepartmentInScope(DataScopeFilter scope, int currentUserId, int? departmentId)
    {
        if (scope.IsAll || !departmentId.HasValue)
        {
            return;
        }

        if (scope.DepartmentIds.Contains(departmentId.Value))
        {
            return;
        }

        throw new BadRequestException("无权操作所选部门的数据");
    }

    private async Task InvalidateUserCacheAsync(int userId)
    {
        await _cacheService.RemoveAsync(CacheKeys.Users.ById(userId));
        await _cacheService.RemoveByPatternAsync(CacheKeys.Users.Pattern);
    }
}
