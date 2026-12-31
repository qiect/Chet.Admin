using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Application.Modules.Identity.Dtos;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Mappings;
using Chet.Admin.Domain.Identity;

namespace Chet.Admin.UnitTests.Common;

/// <summary>
/// 对象映射配置单元测试，验证 Mapster 映射配置在实体转 DTO、敏感字段隐藏以及可空字段局部更新等场景下的映射行为。
/// </summary>
public class MappingTests
{
    /// <summary>
    /// 使用默认映射配置构建的被测对象映射器实例。
    /// </summary>
    private readonly IMapper _mapper = new MapsterObjectMapper(MappingConfiguration.Create());

    /// <summary>
    /// 验证用户实体映射为 <see cref="UserDto"/> 时应保留标识、名称与邮箱，正确带出角色集合，且 DTO 不包含密码哈希等敏感属性。
    /// </summary>
    [Fact]
    public void User_entity_should_map_roles_without_exposing_sensitive_fields()
    {
        var entity = new UserEntity
        {
            Id = 7,
            Name = "Admin",
            Email = "admin@example.com",
            PasswordHash = "secret-hash",
        };
        entity.UserRoles.Add(new UserRoleEntity
        {
            UserId = entity.Id,
            RoleId = 3,
            Role = new RoleEntity { Id = 3, Name = "管理员" },
        });

        var dto = _mapper.Map<UserDto>(entity);

        Assert.Equal(entity.Id, dto.Id);
        Assert.Equal(entity.Name, dto.Name);
        Assert.Equal(entity.Email, dto.Email);
        Assert.Single(dto.Roles);
        Assert.Equal("管理员", dto.Roles[0].Name);
        Assert.DoesNotContain("PasswordHash", typeof(UserDto).GetProperties().Select(property => property.Name));
    }

    /// <summary>
    /// 验证使用 <see cref="UserUpdateDto"/> 更新用户实体时，仅已赋值的字段被覆盖，未提供的可空字段保持实体原有值不变。
    /// </summary>
    [Fact]
    public void Nullable_update_values_should_not_overwrite_existing_entity_values()
    {
        var entity = new UserEntity
        {
            Name = "Existing",
            Email = "existing@example.com",
        };
        var update = new UserUpdateDto { Name = "Updated" };

        _mapper.Map(update, entity);

        Assert.Equal("Updated", entity.Name);
        Assert.Equal("existing@example.com", entity.Email);
    }
}
