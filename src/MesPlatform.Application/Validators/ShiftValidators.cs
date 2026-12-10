using FluentValidation;
using MesPlatform.Application.DTOs.Shifts;

namespace MesPlatform.Application.Validators;

public class CreateShiftRequestValidator : AbstractValidator<CreateShiftRequest>
{
    public CreateShiftRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Shift code is required.")
            .MaximumLength(16);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Shift name is required.")
            .MaximumLength(100);

        RuleFor(x => x)
            .Must(x => x.CrossesMidnight ? x.EndTime <= x.StartTime : x.EndTime > x.StartTime)
            .WithMessage("End time must be after start time (unless shift crosses midnight).");
    }
}

public class UpdateShiftRequestValidator : AbstractValidator<UpdateShiftRequest>
{
    public UpdateShiftRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Shift code is required.")
            .MaximumLength(16);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Shift name is required.")
            .MaximumLength(100);

        RuleFor(x => x)
            .Must(x => x.CrossesMidnight ? x.EndTime <= x.StartTime : x.EndTime > x.StartTime)
            .WithMessage("End time must be after start time (unless shift crosses midnight).");
    }
}
