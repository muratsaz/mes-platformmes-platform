using FluentValidation;
using MesPlatform.Application.DTOs.Telemetry;

namespace MesPlatform.Application.Validators;

public class TelemetryIngestRequestValidator : AbstractValidator<TelemetryIngestRequest>
{
    public TelemetryIngestRequestValidator()
    {
        RuleFor(x => x.MachineId)
            .GreaterThan(0).WithMessage("MachineId must be greater than 0.");

        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("Invalid machine status.");

        RuleFor(x => x.Speed)
            .GreaterThanOrEqualTo(0).WithMessage("Speed must be 0 or greater.");

        RuleFor(x => x.Temperature)
            .InclusiveBetween(-50m, 1000m).WithMessage("Temperature must be between -50 and 1000.");

        RuleFor(x => x.GoodCountDelta)
            .GreaterThanOrEqualTo(0).WithMessage("GoodCountDelta must be 0 or greater.");

        RuleFor(x => x.ScrapCountDelta)
            .GreaterThanOrEqualTo(0).WithMessage("ScrapCountDelta must be 0 or greater.");
    }
}

public class BatchTelemetryIngestRequestValidator : AbstractValidator<BatchTelemetryIngestRequest>
{
    public BatchTelemetryIngestRequestValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Telemetry items cannot be empty.")
            .Must(items => items is not null && items.Count <= 200)
            .WithMessage("A batch can contain at most 200 telemetry items.");

        RuleForEach(x => x.Items)
            .SetValidator(new TelemetryIngestRequestValidator());
    }
}

public class SimulatorTriggerRequestValidator : AbstractValidator<SimulatorTriggerRequest>
{
    private static readonly HashSet<string> AllowedScenarios = new(StringComparer.OrdinalIgnoreCase)
    {
        "Fault",
        "Overheat",
        "LowSpeed",
        "Recover"
    };

    public SimulatorTriggerRequestValidator()
    {
        RuleFor(x => x.MachineId)
            .GreaterThan(0).WithMessage("MachineId must be greater than 0.");

        RuleFor(x => x.Scenario)
            .NotEmpty().WithMessage("Scenario is required.")
            .Must(s => !string.IsNullOrWhiteSpace(s) && AllowedScenarios.Contains(s.Trim()))
            .WithMessage("Scenario must be one of: Fault, Overheat, LowSpeed, Recover.");

        RuleFor(x => x.DurationSeconds)
            .InclusiveBetween(5, 600).WithMessage("DurationSeconds must be between 5 and 600.");
    }
}
