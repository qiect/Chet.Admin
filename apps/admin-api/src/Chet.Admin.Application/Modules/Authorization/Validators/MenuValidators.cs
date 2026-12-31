using Chet.Admin.Application.Modules.Authorization.Dtos;
using FluentValidation;

namespace Chet.Admin.Application.Modules.Authorization.Validators;

/// <summary>
/// 菜单创建数据传输对象的校验器：要求名称、路径、类型必填并限制最大长度，同时约束权限标识长度。
/// </summary>
public sealed class MenuCreateDtoValidator : AbstractValidator<MenuCreateDto>
{
    /// <summary>
    /// 初始化菜单创建校验规则。
    /// </summary>
    public MenuCreateDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Path).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Type).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Permission).MaximumLength(100).When(x => x.Permission != null);
    }
}

/// <summary>
/// 菜单更新数据传输对象的校验器：仅对已提供的可选字段校验最大长度。
/// </summary>
public sealed class MenuUpdateDtoValidator : AbstractValidator<MenuUpdateDto>
{
    /// <summary>
    /// 初始化菜单更新校验规则。
    /// </summary>
    public MenuUpdateDtoValidator()
    {
        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);
        RuleFor(x => x.Path).MaximumLength(255).When(x => x.Path != null);
        RuleFor(x => x.Type).MaximumLength(20).When(x => x.Type != null);
        RuleFor(x => x.Permission).MaximumLength(100).When(x => x.Permission != null);
    }
}
