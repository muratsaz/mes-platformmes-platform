using FluentValidation;
using MesPlatform.Application.DTOs.DowntimeReasons;

namespace MesPlatform.Application.Validators;

public class CreateDowntimeReasonRequestValidator : AbstractValidator<CreateDowntimeReasonRequest>
{
    public CreateDowntimeReasonRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Downtime reason code is required.")
            .MaximumLength(50);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Downtime reason name is required.")
            .MaximumLength(200);

        RuleFor(x => x.Category)
            .NotEmpty().WithMessage("Downtime reason category is required.")
            .MaximumLength(100);
    }
}

public class UpdateDowntimeReasonRequestValidator : AbstractValidator<UpdateDowntimeReasonRequest>
{
    public UpdateDowntimeReasonRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Downtime reason code is required.")
            .MaximumLength(50);

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Downtime reason name is required.")
            .MaximumLength(200);

        RuleFor(x => x.Category)
            .NotEmpty().WithMessage("Downtime reason category is required.")
            .MaximumLength(100);
    }
}
