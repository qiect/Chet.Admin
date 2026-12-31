using FluentValidation;
using Chet.Admin.Application.Modules.Identity.Dtos;

namespace Chet.Admin.Application.Modules.Identity.Validators;

/// <summary>
/// 用户创建DTO验证器
/// </summary>
public class UserCreateDtoValidator : AbstractValidator<UserCreateDto>
{
    /// <summary>
    /// 验证规则配置
    /// </summary>
    public UserCreateDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("用户名不能为空")
            .MaximumLength(100).WithMessage("用户名长度不能超过100个字符");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("邮箱不能为空")
            .EmailAddress().WithMessage("请输入有效的邮箱地址")
            .MaximumLength(255).WithMessage("邮箱长度不能超过255个字符");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("密码不能为空")
            .MinimumLength(6).WithMessage("密码长度不能少于6个字符");
    }
}
