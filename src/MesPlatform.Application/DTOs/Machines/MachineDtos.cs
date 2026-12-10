using MesPlatform.Domain.Enums;

namespace MesPlatform.Application.DTOs.Machines;

public record ActiveWorkOrderSummaryDto(
    int Id,
    string OrderNumber,
    string ProductCode,
    string ProductName,
    int TargetQuantity,
    int ProducedQuantity,
    int ScrapQuantity,
    decimal CompletionPercentage);

public record MachineDto(
    int Id,
    int ProductionLineId,
    string ProductionLineName,
    int PlantId,
    string PlantName,
    string Code,
    string Name,
    string MachineType,
    decimal IdealCycleTimeSeconds,
    decimal MaxTemperatureThreshold,
    decimal MinSpeedThreshold,
    int MaxDowntimeAlertMinutes,
    MachineStatus Status,
    bool IsActive,
    ActiveWorkOrderSummaryDto? ActiveWorkOrderSummary,
    DateTime CreatedAtUtc);

public record CreateMachineRequest(
    int ProductionLineId,
    string Code,
    string Name,
    string MachineType,
    decimal IdealCycleTimeSeconds,
    decimal MaxTemperatureThreshold,
    decimal MinSpeedThreshold,
    int MaxDowntimeAlertMinutes = 15,
    bool IsActive = true);

public record UpdateMachineRequest(
    int ProductionLineId,
    string Code,
    string Name,
    string MachineType,
    decimal IdealCycleTimeSeconds,
    decimal MaxTemperatureThreshold,
    decimal MinSpeedThreshold,
    int MaxDowntimeAlertMinutes,
    bool IsActive);

public record UpdateMachineStatusRequest(
    MachineStatus Status);
