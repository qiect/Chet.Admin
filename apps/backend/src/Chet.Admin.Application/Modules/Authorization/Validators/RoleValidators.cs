using Chet.Admin.Application.Modules.Authorization.Dtos;
using FluentValidation;

namespace Chet.Admin.Application.Modules.Authorization.Validators;

/// <summary>
/// 角色创建数据传输对象的校验器：要求角色编码与名称必填并限制最大长度，同时约束描述长度。
/// </summary>
public sealed class RoleCreateDtoValidator : AbstractValidator<RoleCreateDto>
{
    /// <summary>
    /// 初始化角色创建校验规则。
    /// </summary>
    public RoleCreateDtoValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

/// <summary>
/// 角色更新数据传输对象的校验器：对已提供的字段校验长度，并限定数据权限范围取值。
/// </summary>
public sealed class RoleUpdateDtoValidator : AbstractValidator<RoleUpdateDto>
{
    /// <summary>
    /// 初始化角色更新校验规则，数据权限范围仅允许 All、Self、Dept、DeptAndChild、Custom。
    /// </summary>
    public RoleUpdateDtoValidator()
    {
        RuleFor(x => x.Code).MaximumLength(50).When(x => x.Code != null);
        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
        RuleFor(x => x.DataScope)
            .Must(scope => scope is "All" or "Self" or "Dept" or "DeptAndChild" or "Custom")
            .When(x => x.DataScope != null)
            .WithMessage("无效的数据权限范围");
    }
}

/// <summary>
/// 角色数据权限范围更新请求的校验器：要求数据权限范围合法，且自定义范围必须至少指定一个部门。
/// </summary>
public sealed class UpdateDataScopeDtoValidator : AbstractValidator<UpdateDataScopeDto>
{
    /// <summary>
    /// 初始化数据权限范围更新校验规则。
    /// </summary>
    public UpdateDataScopeDtoValidator()
    {
        RuleFor(x => x.DataScope)
            .NotEmpty()
            .Must(scope => scope is "All" or "Self" or "Dept" or "DeptAndChild" or "Custom")
            .WithMessage("无效的数据权限范围");
        RuleFor(x => x.CustomDeptIds)
            .NotEmpty()
            .When(x => x.DataScope == "Custom")
            .WithMessage("自定义数据权限必须至少指定一个部门");
    }
}
