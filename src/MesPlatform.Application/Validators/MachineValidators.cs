using FluentValidation;
using MesPlatform.Application.DTOs.Machines;

namespace MesPlatform.Application.Validators;

public class CreateMachineRequestValidator : AbstractValidator<CreateMachineRequest>
{
    public CreateMachineRequestValidator()
    {
        RuleFor(x => x.ProductionLineId)
            .GreaterThan(0).WithMessage("A valid production line is required.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Machine code is required.")
            .MaximumLength(50);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Machine name is required.")
            .MaximumLength(200);

        RuleFor(x => x.MachineType)
            .NotEmpty().WithMessage("Machine type is required.")
            .MaximumLength(100);

        RuleFor(x => x.IdealCycleTimeSeconds)
            .GreaterThan(0).WithMessage("Ideal cycle time must be greater than 0.");

        RuleFor(x => x.MaxTemperatureThreshold)
            .GreaterThan(0).WithMessage("Max temperature threshold must be greater than 0.");

        RuleFor(x => x.MinSpeedThreshold)
            .GreaterThanOrEqualTo(0).WithMessage("Min speed threshold must be 0 or greater.");

        RuleFor(x => x.MaxDowntimeAlertMinutes)
            .GreaterThan(0).WithMessage("Max downtime alert minutes must be greater than 0.");
    }
}

public class UpdateMachineRequestValidator : AbstractValidator<UpdateMachineRequest>
{
    public UpdateMachineRequestValidator()
    {
        RuleFor(x => x.ProductionLineId)
            .GreaterThan(0).WithMessage("A valid production line is required.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Machine code is required.")
            .MaximumLength(50);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Machine name is required.")
            .MaximumLength(200);

        RuleFor(x => x.MachineType)
            .NotEmpty().WithMessage("Machine type is required.")
            .MaximumLength(100);

        RuleFor(x => x.IdealCycleTimeSeconds)
            .GreaterThan(0).WithMessage("Ideal cycle time must be greater than 0.");

        RuleFor(x => x.MaxTemperatureThreshold)
            .GreaterThan(0).WithMessage("Max temperature threshold must be greater than 0.");

        RuleFor(x => x.MinSpeedThreshold)
            .GreaterThanOrEqualTo(0).WithMessage("Min speed threshold must be 0 or greater.");

        RuleFor(x => x.MaxDowntimeAlertMinutes)
            .GreaterThan(0).WithMessage("Max downtime alert minutes must be greater than 0.");
    }
}

public class UpdateMachineStatusRequestValidator : AbstractValidator<UpdateMachineStatusRequest>
{
    public UpdateMachineStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("Invalid machine status.");
    }
}
