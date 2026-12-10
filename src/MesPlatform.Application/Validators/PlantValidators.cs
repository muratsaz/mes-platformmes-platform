using FluentValidation;
using MesPlatform.Application.DTOs.Plants;

namespace MesPlatform.Application.Validators;

public class CreatePlantRequestValidator : AbstractValidator<CreatePlantRequest>
{
    public CreatePlantRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Plant code is required.")
            .MaximumLength(50);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Plant name is required.")
            .MaximumLength(200);

        RuleFor(x => x.Location)
            .NotEmpty().WithMessage("Plant location is required.")
            .MaximumLength(300);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .When(x => x.Description is not null);
    }
}

public class UpdatePlantRequestValidator : AbstractValidator<UpdatePlantRequest>
{
    public UpdatePlantRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Plant code is required.")
            .MaximumLength(50);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Plant name is required.")
            .MaximumLength(200);

        RuleFor(x => x.Location)
            .NotEmpty().WithMessage("Plant location is required.")
            .MaximumLength(300);

        RuleFor(x => x.Description)
            .MaximumLength(1000)
            .When(x => x.Description is not null);
    }
}
