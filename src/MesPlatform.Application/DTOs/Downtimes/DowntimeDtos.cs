namespace MesPlatform.Application.DTOs.Downtimes;

public record DowntimeEventDto(
    int Id,
    int MachineId,
    string MachineCode,
    string MachineName,
    int ProductionLineId,
    int? WorkOrderId,
    string? WorkOrderNumber,
    int? ShiftId,
    string? ShiftName,
    int? DowntimeReasonId,
    string? DowntimeReasonCode,
    string? DowntimeReasonName,
    bool? IsPlanned,
    DateTime StartedAtUtc,
    DateTime? EndedAtUtc,
    int DurationSeconds,
    bool IsOpen,
    string? Notes,
    int? AssignedByUserId,
    string? AssignedByUsername);

public record AssignDowntimeReasonRequest(
    int DowntimeReasonId,
    string? Notes);
