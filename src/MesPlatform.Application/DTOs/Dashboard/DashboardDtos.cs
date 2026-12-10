namespace MesPlatform.Application.DTOs.Dashboard;

public record MachineStatusCountsDto(
    int Running,
    int Idle,
    int Down,
    int Maintenance,
    int Total);

public record DowntimeParetoItemDto(
    string ReasonName,
    int EventCount,
    int TotalDurationSeconds,
    decimal Percentage);

public record DashboardSummaryDto(
    MachineStatusCountsDto MachineCounts,
    int ActiveAlertsCount,
    int CriticalAlertsCount,
    int OpenDowntimesCount,
    decimal AverageOeePercent,
    decimal AverageAvailabilityPercent,
    decimal AveragePerformancePercent,
    decimal AverageQualityPercent,
    IReadOnlyList<DowntimeParetoItemDto> TopDowntimeReasons,
    DateTime GeneratedAtUtc);
