using MesPlatform.Domain.Enums;

namespace MesPlatform.Application.DTOs.WorkOrders;

public record WorkOrderDto(
    int Id,
    string OrderNumber,
    int MachineId,
    string MachineCode,
    string MachineName,
    int? ShiftId,
    string? ShiftName,
    string ProductCode,
    string ProductName,
    int TargetQuantity,
    int ProducedQuantity,
    int ScrapQuantity,
    decimal CompletionPercentage,
    DateTime PlannedStartUtc,
    DateTime PlannedEndUtc,
    DateTime? ActualStartUtc,
    DateTime? ActualEndUtc,
    WorkOrderStatus Status,
    DateTime CreatedAtUtc);

public record CreateWorkOrderRequest(
    string OrderNumber,
    int MachineId,
    int? ShiftId,
    string ProductCode,
    string ProductName,
    int TargetQuantity,
    DateTime PlannedStartUtc,
    DateTime PlannedEndUtc);

public record UpdateWorkOrderRequest(
    string OrderNumber,
    int MachineId,
    int? ShiftId,
    string ProductCode,
    string ProductName,
    int TargetQuantity,
    int ProducedQuantity,
    int ScrapQuantity,
    DateTime PlannedStartUtc,
    DateTime PlannedEndUtc);

public record UpdateWorkOrderStatusRequest(
    WorkOrderStatus Status);
