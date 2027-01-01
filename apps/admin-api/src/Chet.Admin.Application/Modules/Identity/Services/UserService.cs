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

/// <summary>
/// 用户服务实现，提供用户的查询、创建、更新、删除、角色分配、密码修改与资料维护功能。
/// </summary>
/// <remarks>
/// 除个人资料与密码修改等自助操作外，用户管理操作均会校验当前登录用户的数据权限范围；
/// 写操作完成后会清理用户相关缓存，涉及密码或角色变更时会递增令牌版本并清空刷新令牌，使已签发的会话失效。
/// </remarks>
public class UserService : IUserService
{
    /// <summary>
    /// 用户仓储
    /// </summary>
    private readonly IUserRepository _userRepository;

    /// <summary>
    /// 工作单元，提供数据库上下文与统一保存能力
    /// </summary>
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>
    /// 缓存服务，用于用户数据缓存与缓存失效
    /// </summary>
    private readonly ICacheService _cacheService;

    /// <summary>
    /// 密码服务，用于密码策略校验、哈希与校验
    /// </summary>
    private readonly IPasswordService _passwordService;

    /// <summary>
    /// 数据权限服务，用于解析当前用户可见的数据范围
    /// </summary>
    private readonly IDataScopeService _dataScopeService;

    /// <summary>
    /// 对象映射器
    /// </summary>
    private readonly IMapper _mapper;

    /// <summary>
    /// 当前登录用户访问器
    /// </summary>
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// 日志记录器
    /// </summary>
    private readonly ILogger<UserService> _logger;

    /// <summary>
    /// 初始化用户服务
    /// </summary>
    /// <param name="userRepository">用户仓储</param>
    /// <param name="unitOfWork">工作单元</param>
    /// <param name="cacheService">缓存服务</param>
    /// <param name="passwordService">密码服务</param>
    /// <param name="dataScopeService">数据权限服务</param>
    /// <param name="mapper">对象映射器</param>
    /// <param name="currentUser">当前登录用户访问器</param>
    /// <param name="logger">日志记录器</param>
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

    /// <summary>
    /// 根据用户 ID 获取用户信息，结果通过缓存服务缓存；返回前校验目标用户是否在当前用户的数据范围内。
    /// </summary>
    /// <param name="id">用户 ID</param>
    /// <returns>用户信息</returns>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    /// <exception cref="NotFoundException">用户不存在或不在当前用户的数据范围内时抛出</exception>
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

    /// <summary>
    /// 获取全部用户信息，结果通过缓存服务缓存；非全局数据范围时仅返回当前用户及可见部门内的用户。
    /// </summary>
    /// <returns>当前用户数据权限范围内的用户集合</returns>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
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

    /// <summary>
    /// 分页查询用户，支持按姓名或邮箱关键字筛选，直接查询数据库并按数据权限范围过滤，结果按用户 ID 倒序返回。
    /// </summary>
    /// <param name="request">分页请求参数，方法内会先规范化分页参数</param>
    /// <returns>用户分页结果</returns>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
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

    /// <summary>
    /// 创建新用户：校验目标部门的数据权限与密码策略，哈希保存密码并标记首次登录需修改密码，
    /// 可选地为用户分配角色，完成后清理用户相关缓存。
    /// </summary>
    /// <param name="userCreateDto">用户创建信息</param>
    /// <returns>创建后的用户信息</returns>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    /// <exception cref="BadRequestException">邮箱已被其他用户使用、所选部门超出数据权限范围或密码不符合密码策略时抛出</exception>
    /// <remarks>用户记录与角色关联分两次保存，不在同一事务内。</remarks>
    public async Task<UserDto> CreateUserAsync(UserCreateDto userCreateDto)
    {
        _logger.LogInformation("Creating user: {Email}", userCreateDto.Email);

        var (scope, currentUserId) = await ResolveScopeAsync();
        EnsureDepartmentInScope(scope, currentUserId, userCreateDto.DepartmentId);
        _passwordService.Validate(userCreateDto.Password);
        await EnsureEmailAvailableAsync(userCreateDto.Email);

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

    /// <summary>
    /// 更新用户信息：校验数据权限、邮箱唯一性与密码策略后更新基础资料；若修改密码或角色，
    /// 会递增令牌版本并清空刷新令牌使已有会话失效，最后清理用户相关缓存。
    /// </summary>
    /// <param name="id">目标用户 ID</param>
    /// <param name="userUpdateDto">用户更新信息，未提供或为空的字段保持原值</param>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    /// <exception cref="NotFoundException">目标用户不存在或不在当前用户的数据范围内时抛出</exception>
    /// <exception cref="BadRequestException">邮箱已被其他用户使用、所选部门超出数据权限范围或密码不符合密码策略时抛出</exception>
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

        // 仅更新提供了值的字段，避免空白字符串或未提供的字段覆盖原有数据
        if (!string.IsNullOrWhiteSpace(userUpdateDto.Name))
        {
            user.Name = userUpdateDto.Name;
        }

        if (!string.IsNullOrWhiteSpace(userUpdateDto.Email))
        {
            var email = userUpdateDto.Email.Trim();
            if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                await EnsureEmailAvailableAsync(email, id);
            }

            user.Email = email;
        }

        if (userUpdateDto.DepartmentId.HasValue)
        {
            EnsureDepartmentInScope(scope, currentUserId, userUpdateDto.DepartmentId);
            user.DepartmentId = userUpdateDto.DepartmentId;
        }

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

    /// <summary>
    /// 删除用户：校验数据权限且不允许删除当前登录用户，删除成功后清理用户相关缓存。
    /// </summary>
    /// <param name="id">目标用户 ID</param>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    /// <exception cref="NotFoundException">目标用户不存在或不在当前用户的数据范围内时抛出</exception>
    /// <exception cref="BadRequestException">目标用户为当前登录用户时抛出</exception>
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

    /// <summary>
    /// 解除用户登录锁定：清空登录失败次数与锁定截止时间，并清理用户相关缓存。
    /// </summary>
    /// <param name="id">目标用户 ID</param>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    /// <exception cref="NotFoundException">目标用户不存在或不在当前用户的数据范围内时抛出</exception>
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

    /// <summary>
    /// 覆盖式分配用户角色：先移除现有角色关联再写入新角色，同时递增令牌版本并清空刷新令牌使旧会话失效，
    /// 最后清理用户相关缓存。
    /// </summary>
    /// <param name="userId">目标用户 ID</param>
    /// <param name="roleIds">新的角色 ID 列表，传入空列表将清空该用户的全部角色</param>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    /// <exception cref="NotFoundException">目标用户不存在或不在当前用户的数据范围内时抛出</exception>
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

    /// <summary>
    /// 创建用户并同时分配指定角色：校验目标部门的数据权限与密码策略，哈希保存密码并标记首次登录需修改密码，
    /// 完成后清理用户相关缓存。
    /// </summary>
    /// <param name="dto">用户创建信息</param>
    /// <param name="roleIds">要分配的角色 ID 列表</param>
    /// <returns>创建后的用户信息</returns>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    /// <exception cref="BadRequestException">邮箱已被其他用户使用、所选部门超出数据权限范围或密码不符合密码策略时抛出</exception>
    /// <remarks>用户记录与角色关联分两次保存，不在同一事务内。</remarks>
    public async Task<UserDto> CreateUserWithRolesAsync(UserCreateDto dto, List<int> roleIds)
    {
        _logger.LogInformation("Creating user with roles: {Email}", dto.Email);

        var (scope, currentUserId) = await ResolveScopeAsync();
        EnsureDepartmentInScope(scope, currentUserId, dto.DepartmentId);
        _passwordService.Validate(dto.Password);
        await EnsureEmailAvailableAsync(dto.Email);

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

    /// <summary>
    /// 修改指定用户的密码：校验旧密码、新旧密码不可相同及新密码策略，更新密码哈希并清除强制改密标记，
    /// 同时递增令牌版本、清空刷新令牌使旧会话失效，最后清理用户相关缓存。
    /// </summary>
    /// <param name="userId">目标用户 ID</param>
    /// <param name="oldPassword">旧密码明文，用于验证操作者身份</param>
    /// <param name="newPassword">新密码明文，必须满足密码策略且与旧密码不同</param>
    /// <exception cref="NotFoundException">目标用户不存在时抛出</exception>
    /// <exception cref="BadRequestException">旧密码不正确、新密码与旧密码相同或新密码不符合密码策略时抛出</exception>
    /// <remarks>此方法不校验当前操作者的数据权限范围，调用方需自行确认有权修改目标用户的密码。</remarks>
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

    /// <summary>
    /// 更新用户个人资料：仅在名称非空白时更新名称，仅在头像参数非 null 时更新头像，完成后清理用户相关缓存。
    /// </summary>
    /// <param name="userId">目标用户 ID</param>
    /// <param name="name">新的用户名，为 null 或空白时不修改</param>
    /// <param name="avatar">新的头像地址，为 null 时不修改</param>
    /// <exception cref="NotFoundException">目标用户不存在时抛出</exception>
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

    /// <summary>
    /// 校验邮箱未被其他用户占用：若已存在同邮箱用户（排除指定用户自身）则抛出异常，
    /// 避免依赖唯一索引在保存时抛出 DbUpdateException 导致 500。
    /// </summary>
    /// <param name="email">待校验的邮箱地址</param>
    /// <param name="excludeUserId">允许占用该邮箱的用户 ID（更新场景传入当前用户 ID），新建时为空</param>
    /// <exception cref="BadRequestException">邮箱已被其他用户使用时抛出</exception>
    private async Task EnsureEmailAvailableAsync(string email, int? excludeUserId = null)
    {
        var existingUser = await _userRepository.GetByEmailAsync(email.Trim());
        if (existingUser != null && existingUser.Id != excludeUserId)
        {
            throw new BadRequestException("邮箱已被其他用户使用");
        }
    }

    /// <summary>
    /// 解析当前登录用户 ID 及其数据权限范围
    /// </summary>
    /// <returns>当前用户 ID 与数据范围过滤器组成的元组</returns>
    /// <exception cref="UnauthorizedAccessException">当前请求未登录或登录状态已失效时抛出</exception>
    private async Task<(DataScopeFilter Scope, int CurrentUserId)> ResolveScopeAsync()
    {
        var currentUserId = _currentUser.UserId
            ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");
        var scope = await _dataScopeService.ResolveAsync(currentUserId);
        return (scope, currentUserId);
    }

    /// <summary>
    /// 校验目标用户是否在当前用户的数据权限范围内；全局范围、包含本人或目标部门可见时通过，
    /// 否则按用户不存在处理并抛出异常，避免泄露目标数据的存在性。
    /// </summary>
    /// <param name="scope">当前用户的数据范围过滤器</param>
    /// <param name="currentUserId">当前登录用户 ID</param>
    /// <param name="targetUserId">目标用户 ID</param>
    /// <param name="targetDepartmentId">目标用户所属部门 ID，可为空</param>
    /// <exception cref="NotFoundException">目标用户不在当前用户的数据范围内时抛出</exception>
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

    /// <summary>
    /// 校验目标部门是否在当前用户的数据权限范围内；全局数据范围或未指定部门时直接通过，
    /// 否则要求目标部门属于可见部门集合。
    /// </summary>
    /// <param name="scope">当前用户的数据范围过滤器</param>
    /// <param name="currentUserId">当前登录用户 ID（预留参数，当前实现未使用）</param>
    /// <param name="departmentId">待校验的部门 ID，可为空</param>
    /// <exception cref="BadRequestException">目标部门不在当前用户的数据范围内时抛出</exception>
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

    /// <summary>
    /// 使用户相关缓存失效：移除指定用户的详情缓存，并按模式清除用户列表缓存。
    /// </summary>
    /// <param name="userId">发生变更的用户 ID</param>
    private async Task InvalidateUserCacheAsync(int userId)
    {
        await _cacheService.RemoveAsync(CacheKeys.Users.ById(userId));
        await _cacheService.RemoveByPatternAsync(CacheKeys.Users.Pattern);
    }
}
