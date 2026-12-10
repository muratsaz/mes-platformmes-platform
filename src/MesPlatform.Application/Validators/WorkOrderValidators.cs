using FluentValidation;
using MesPlatform.Application.DTOs.WorkOrders;

namespace MesPlatform.Application.Validators;

public class CreateWorkOrderRequestValidator : AbstractValidator<CreateWorkOrderRequest>
{
    public CreateWorkOrderRequestValidator()
    {
        RuleFor(x => x.OrderNumber)
            .NotEmpty().WithMessage("Order number is required.")
            .MaximumLength(100);

        RuleFor(x => x.MachineId)
            .GreaterThan(0).WithMessage("A valid machine is required.");

        RuleFor(x => x.ShiftId)
            .GreaterThan(0)
            .When(x => x.ShiftId.HasValue);

        RuleFor(x => x.ProductCode)
            .NotEmpty().WithMessage("Product code is required.")
            .MaximumLength(100);

        RuleFor(x => x.ProductName)
            .NotEmpty().WithMessage("Product name is required.")
            .MaximumLength(200);

        RuleFor(x => x.TargetQuantity)
            .GreaterThan(0).WithMessage("Target quantity must be greater than 0.");

        RuleFor(x => x.PlannedEndUtc)
            .GreaterThan(x => x.PlannedStartUtc)
            .WithMessage("Planned end time must be after planned start time.");
    }
}

public class UpdateWorkOrderRequestValidator : AbstractValidator<UpdateWorkOrderRequest>
{
    public UpdateWorkOrderRequestValidator()
    {
        RuleFor(x => x.OrderNumber)
            .NotEmpty().WithMessage("Order number is required.")
            .MaximumLength(100);

        RuleFor(x => x.MachineId)
            .GreaterThan(0).WithMessage("A valid machine is required.");

        RuleFor(x => x.ShiftId)
            .GreaterThan(0)
            .When(x => x.ShiftId.HasValue);

        RuleFor(x => x.ProductCode)
            .NotEmpty().WithMessage("Product code is required.")
            .MaximumLength(100);

        RuleFor(x => x.ProductName)
            .NotEmpty().WithMessage("Product name is required.")
            .MaximumLength(200);

        RuleFor(x => x.TargetQuantity)
            .GreaterThan(0).WithMessage("Target quantity must be greater than 0.");

        RuleFor(x => x.ProducedQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("Produced quantity cannot be negative.");

        RuleFor(x => x.ScrapQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("Scrap quantity cannot be negative.");

        RuleFor(x => x.PlannedEndUtc)
            .GreaterThan(x => x.PlannedStartUtc)
            .WithMessage("Planned end time must be after planned start time.");
    }
}

public class UpdateWorkOrderStatusRequestValidator : AbstractValidator<UpdateWorkOrderStatusRequest>
{
    public UpdateWorkOrderStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("Invalid work order status.");
    }
}
