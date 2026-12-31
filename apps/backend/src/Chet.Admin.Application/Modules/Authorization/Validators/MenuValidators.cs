using Chet.Admin.Application.Modules.Authorization.Dtos;
using FluentValidation;

namespace Chet.Admin.Application.Modules.Authorization.Validators;

public sealed class MenuCreateDtoValidator : AbstractValidator<MenuCreateDto>
{
    public MenuCreateDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Path).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Type).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Permission).MaximumLength(100).When(x => x.Permission != null);
    }
}

public sealed class MenuUpdateDtoValidator : AbstractValidator<MenuUpdateDto>
{
    public MenuUpdateDtoValidator()
    {
        RuleFor(x => x.Name).MaximumLength(100).When(x => x.Name != null);
        RuleFor(x => x.Path).MaximumLength(255).When(x => x.Path != null);
        RuleFor(x => x.Type).MaximumLength(20).When(x => x.Type != null);
        RuleFor(x => x.Permission).MaximumLength(100).When(x => x.Permission != null);
    }
}
