using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Application.Modules.Identity.Dtos;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Mappings;
using Chet.Admin.Domain.Identity;

namespace Chet.Admin.UnitTests.Common;

public class MappingTests
{
    private readonly IMapper _mapper = new MapsterObjectMapper(MappingConfiguration.Create());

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
