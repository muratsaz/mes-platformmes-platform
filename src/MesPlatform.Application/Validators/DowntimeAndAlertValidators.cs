using FluentValidation;
using MesPlatform.Application.DTOs.Downtimes;

namespace MesPlatform.Application.Validators;

public class AssignDowntimeReasonRequestValidator : AbstractValidator<AssignDowntimeReasonRequest>
{
    public AssignDowntimeReasonRequestValidator()
    {
        RuleFor(x => x.DowntimeReasonId)
            .GreaterThan(0);

        RuleFor(x => x.Notes)
            .MaximumLength(1000)
            .When(x => x.Notes is not null);
    }
}
