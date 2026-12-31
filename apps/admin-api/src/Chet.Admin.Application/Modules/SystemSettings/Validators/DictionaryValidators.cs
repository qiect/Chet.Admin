using Chet.Admin.Application.Modules.SystemSettings.Dtos;
using FluentValidation;

namespace Chet.Admin.Application.Modules.SystemSettings.Validators;

/// <summary>
/// 字典创建数据传输对象的校验器：要求字典类型与名称必填，值、标签非空并限制各字段最大长度。
/// </summary>
public sealed class DictionaryCreateDtoValidator : AbstractValidator<DictionaryCreateDto>
{
    /// <summary>
    /// 初始化字典创建校验规则。
    /// </summary>
    public DictionaryCreateDtoValidator()
    {
        RuleFor(x => x.DictType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Value).NotNull().MaximumLength(255);
        RuleFor(x => x.Label).NotNull().MaximumLength(255);
    }
}

/// <summary>
/// 字典更新数据传输对象的校验器：仅对已提供的可选字段校验最大长度。
/// </summary>
public sealed class DictionaryUpdateDtoValidator : AbstractValidator<DictionaryUpdateDto>
{
    /// <summary>
    /// 初始化字典更新校验规则。
    /// </summary>
    public DictionaryUpdateDtoValidator()
    {
        RuleFor(x => x.DictType).MaximumLength(100).When(x => x.DictType != null);
        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);
        RuleFor(x => x.Value).MaximumLength(255).When(x => x.Value != null);
        RuleFor(x => x.Label).MaximumLength(255).When(x => x.Label != null);
    }
}
