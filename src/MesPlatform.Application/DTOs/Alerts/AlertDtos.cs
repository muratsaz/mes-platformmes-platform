using MesPlatform.Domain.Enums;

namespace MesPlatform.Application.DTOs.Alerts;

public record AlertDto(
    int Id,
    int MachineId,
    string MachineCode,
    string MachineName,
    int ProductionLineId,
    string ProductionLineName,
    int PlantId,
    AlertType AlertType,
    AlertSeverity Severity,
    AlertStatus Status,
    string Title,
    string Message,
    decimal? TriggeredValue,
    decimal? ThresholdValue,
    DateTime CreatedAtUtc,
    DateTime? AcknowledgedAtUtc,
    int? AcknowledgedByUserId,
    string? AcknowledgedByUsername,
    DateTime? ResolvedAtUtc,
    int? ResolvedByUserId,
    string? ResolvedByUsername);
