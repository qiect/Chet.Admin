using Chet.Admin.Application.Modules.Authorization.Dtos;
using FluentValidation;

namespace Chet.Admin.Application.Modules.Authorization.Validators;

public sealed class RoleCreateDtoValidator : AbstractValidator<RoleCreateDto>
{
    public RoleCreateDtoValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class RoleUpdateDtoValidator : AbstractValidator<RoleUpdateDto>
{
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

public sealed class UpdateDataScopeDtoValidator : AbstractValidator<UpdateDataScopeDto>
{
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
