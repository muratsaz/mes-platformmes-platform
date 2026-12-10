using MesPlatform.Domain.Enums;

namespace MesPlatform.Application.DTOs.Telemetry;

public record TelemetryIngestRequest(
    int MachineId,
    MachineStatus Status,
    decimal Speed,
    decimal Temperature,
    int GoodCountDelta,
    int ScrapCountDelta,
    DateTime? TimestampUtc = null);

public record BatchTelemetryIngestRequest(
    List<TelemetryIngestRequest> Items);

public record TelemetryPointDto(
    long Id,
    int MachineId,
    int? WorkOrderId,
    DateTime Timestamp,
    MachineStatus Status,
    decimal Speed,
    decimal Temperature,
    int GoodCountDelta,
    int ScrapCountDelta);

public record MachineLiveStateDto(
    int MachineId,
    string MachineCode,
    string MachineName,
    string MachineType,
    int ProductionLineId,
    string ProductionLineName,
    int PlantId,
    string PlantName,
    MachineStatus Status,
    decimal Speed,
    decimal Temperature,
    decimal IdealCycleTimeSeconds,
    decimal MaxTemperatureThreshold,
    decimal MinSpeedThreshold,
    DateTime LastUpdatedUtc,
    int? ActiveWorkOrderId,
    string? ActiveWorkOrderNumber,
    string? ProductName,
    int? TargetQuantity,
    int? ProducedQuantity,
    int? ScrapQuantity,
    decimal? CompletionPercentage,
    decimal CurrentOeePercent = 0m,
    decimal AvailabilityPercent = 0m,
    decimal PerformancePercent = 0m,
    decimal QualityPercent = 0m);

public record SimulatorMachineInfoDto(
    int Id,
    string Code,
    string Name,
    string MachineType,
    decimal IdealCycleTimeSeconds,
    decimal MaxTemperatureThreshold,
    decimal MinSpeedThreshold,
    MachineStatus Status);

public record SimulatorTriggerRequest(
    int MachineId,
    string Scenario,
    int DurationSeconds = 45);

public record SimulatorCommandDto(
    int MachineId,
    string MachineCode,
    string Scenario,
    int DurationSeconds,
    DateTime IssuedAtUtc);
