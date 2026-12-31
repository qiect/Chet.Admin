using System.Collections;
using System.Reflection;
using Chet.Admin.Application.Modules.Authorization.Dtos.Role;
using Chet.Admin.Application.Modules.Identity.Dtos.User;
using Chet.Admin.Domain.Role;
using Chet.Admin.Domain.User;

namespace Chet.Admin.Application.Mappings;

/// <summary>
/// Application 层使用的轻量映射端口。
/// 映射实现只复制公开属性，并对用户角色和角色数据范围做显式转换。
/// </summary>
public interface IMapper
{
    TDestination Map<TDestination>(object source);
    TDestination Map<TSource, TDestination>(TSource source);
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination);
}

/// <summary>
/// 基于属性约定的映射实现，避免业务层绑定第三方映射框架。
/// 复杂映射应在对应模块中使用显式转换代码。
/// </summary>
public sealed class ReflectionMapper : IMapper
{
    public TDestination Map<TDestination>(object source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return (TDestination)MapValue(source, typeof(TDestination), null)!;
    }

    public TDestination Map<TSource, TDestination>(TSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return (TDestination)MapValue(source, typeof(TDestination), null)!;
    }

    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return (TDestination)MapValue(source, typeof(TDestination), destination)!;
    }

    private static object? MapValue(object? source, Type destinationType, object? destination)
    {
        if (source is null)
        {
            return null;
        }

        if (destinationType.IsAssignableFrom(source.GetType()))
        {
            return source;
        }

        if (TryGetCollectionElementType(destinationType, out var elementType) && source is IEnumerable values && source is not string)
        {
            var mappedItems = values.Cast<object?>()
                .Select(item => MapValue(item, elementType, null))
                .ToList();

            if (destinationType.IsArray)
            {
                var array = Array.CreateInstance(elementType, mappedItems.Count);
                for (var index = 0; index < mappedItems.Count; index++)
                {
                    array.SetValue(mappedItems[index], index);
                }

                return array;
            }

            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType))!;
            foreach (var item in mappedItems)
            {
                list.Add(item);
            }

            return list;
        }

        var target = destination ?? Activator.CreateInstance(destinationType)
            ?? throw new InvalidOperationException($"无法创建映射目标类型 {destinationType.FullName}");

        CopyMatchingProperties(source, target);
        ApplySpecialMappings(source, target);
        return target;
    }

    private static void CopyMatchingProperties(object source, object target)
    {
        var sourceProperties = source.GetType()
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.CanRead)
            .ToDictionary(property => property.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var destinationProperty in target.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!destinationProperty.CanWrite || !sourceProperties.TryGetValue(destinationProperty.Name, out var sourceProperty))
            {
                continue;
            }

            var value = sourceProperty.GetValue(source);
            if (value is null)
            {
                continue;
            }

            var mapped = MapValue(value, destinationProperty.PropertyType, destinationProperty.GetValue(target));
            if (mapped is null || destinationProperty.PropertyType.IsInstanceOfType(mapped))
            {
                destinationProperty.SetValue(target, mapped);
            }
        }
    }

    private static void ApplySpecialMappings(object source, object target)
    {
        if (source is UserEntity user && target is UserDto userDto)
        {
            userDto.Roles = user.UserRoles.Select(role => new UserRoleInfoDto
            {
                Id = role.RoleId,
                Name = role.Role?.Name ?? string.Empty,
            }).ToList();
            userDto.DepartmentName = null;
        }

        if (source is RoleEntity role && target is RoleDto roleDto)
        {
            roleDto.CustomDeptIds = role.RoleDataScopeDepts.Select(item => item.DepartmentId).ToList();
        }
    }

    private static bool TryGetCollectionElementType(Type type, out Type elementType)
    {
        if (type.IsArray)
        {
            elementType = type.GetElementType()!;
            return true;
        }

        var enumerableType = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            ? type
            : type.GetInterfaces().FirstOrDefault(item => item.IsGenericType && item.GetGenericTypeDefinition() == typeof(IEnumerable<>));

        if (enumerableType is not null)
        {
            elementType = enumerableType.GetGenericArguments()[0];
            return true;
        }

        elementType = null!;
        return false;
    }
}
