using Chet.Admin.Application.Modules.Organization.Dtos;
using FluentValidation;

namespace Chet.Admin.Application.Modules.Organization.Validators;

/// <summary>
/// 部门创建数据传输对象的校验器：要求名称与编码必填并限制最大长度，邮箱非空时校验格式与长度。
/// </summary>
public sealed class DepartmentCreateDtoValidator : AbstractValidator<DepartmentCreateDto>
{
    /// <summary>
    /// 初始化部门创建校验规则。
    /// </summary>
    public DepartmentCreateDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(255).When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}

/// <summary>
/// 部门更新数据传输对象的校验器：对已提供的字段校验最大长度，邮箱非空时校验格式与长度。
/// </summary>
public sealed class DepartmentUpdateDtoValidator : AbstractValidator<DepartmentUpdateDto>
{
    /// <summary>
    /// 初始化部门更新校验规则。
    /// </summary>
    public DepartmentUpdateDtoValidator()
    {
        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);
        RuleFor(x => x.Code).MaximumLength(50).When(x => x.Code != null);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(255).When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}
