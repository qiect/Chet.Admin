using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Application.Modules.Identity.Dtos;
using Chet.Admin.Domain.Identity;
using Mapster;

namespace Chet.Admin.Application.Mappings;

/// <summary>
/// Mapster 映射配置：按属性名精确匹配、忽略空值，并为用户角色与角色数据范围声明显式规则。
/// </summary>
public static class MappingConfiguration
{
    public static TypeAdapterConfig Create()
    {
        var config = new TypeAdapterConfig();
        config.Default
            .NameMatchingStrategy(NameMatchingStrategy.Exact)
            .IgnoreNullValues(true);

        config.NewConfig<UserEntity, UserDto>()
            .Map(dest => dest.Roles, src => src.UserRoles.Select(role => new UserRoleInfoDto
            {
                Id = role.RoleId,
                Name = role.Role != null ? role.Role.Name : string.Empty,
            }).ToList())
            .Ignore(dest => dest.DepartmentName!);

        config.NewConfig<RoleEntity, RoleDto>()
            .Map(dest => dest.CustomDeptIds, src => src.RoleDataScopeDepts.Select(item => item.DepartmentId).ToList());

        return config;
    }
}
