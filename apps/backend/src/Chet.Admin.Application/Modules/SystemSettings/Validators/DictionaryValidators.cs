using Chet.Admin.Application.Modules.SystemSettings.Dtos;
using FluentValidation;

namespace Chet.Admin.Application.Modules.SystemSettings.Validators;

public sealed class DictionaryCreateDtoValidator : AbstractValidator<DictionaryCreateDto>
{
    public DictionaryCreateDtoValidator()
    {
        RuleFor(x => x.DictType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Value).NotNull().MaximumLength(255);
        RuleFor(x => x.Label).NotNull().MaximumLength(255);
    }
}

public sealed class DictionaryUpdateDtoValidator : AbstractValidator<DictionaryUpdateDto>
{
    public DictionaryUpdateDtoValidator()
    {
        RuleFor(x => x.DictType).MaximumLength(100).When(x => x.DictType != null);
        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);
        RuleFor(x => x.Value).MaximumLength(255).When(x => x.Value != null);
        RuleFor(x => x.Label).MaximumLength(255).When(x => x.Label != null);
    }
}
