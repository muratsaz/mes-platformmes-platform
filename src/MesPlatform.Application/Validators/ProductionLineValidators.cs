using FluentValidation;
using MesPlatform.Application.DTOs.ProductionLines;

namespace MesPlatform.Application.Validators;

public class CreateProductionLineRequestValidator : AbstractValidator<CreateProductionLineRequest>
{
    public CreateProductionLineRequestValidator()
    {
        RuleFor(x => x.PlantId)
            .GreaterThan(0).WithMessage("A valid plant is required.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Production line code is required.")
            .MaximumLength(32);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Production line name is required.")
            .MaximumLength(150);

        RuleFor(x => x.SectorType)
            .NotEmpty().WithMessage("Sector type is required.")
            .MaximumLength(64);
    }
}

public class UpdateProductionLineRequestValidator : AbstractValidator<UpdateProductionLineRequest>
{
    public UpdateProductionLineRequestValidator()
    {
        RuleFor(x => x.PlantId)
            .GreaterThan(0).WithMessage("A valid plant is required.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Production line code is required.")
            .MaximumLength(32);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Production line name is required.")
            .MaximumLength(150);

        RuleFor(x => x.SectorType)
            .NotEmpty().WithMessage("Sector type is required.")
            .MaximumLength(64);
    }
}
