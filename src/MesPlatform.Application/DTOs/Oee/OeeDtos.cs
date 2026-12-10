namespace MesPlatform.Application.DTOs.Oee;

public record OeeMetricsDto(
    decimal AvailabilityPercent,
    decimal PerformancePercent,
    decimal QualityPercent,
    decimal OeePercent,
    double PlannedTimeSeconds,
    double ActualRunTimeSeconds,
    double UnplannedDowntimeSeconds,
    double PlannedDowntimeSeconds,
    int GoodCount,
    int ScrapCount,
    int TotalCount);

public record MachineOeeReportDto(
    int MachineId,
    string MachineCode,
    string MachineName,
    int ProductionLineId,
    string ProductionLineName,
    DateTime FromUtc,
    DateTime ToUtc,
    OeeMetricsDto Metrics);

public record LineOeeReportDto(
    int ProductionLineId,
    string ProductionLineCode,
    string ProductionLineName,
    DateTime FromUtc,
    DateTime ToUtc,
    OeeMetricsDto AggregatedMetrics,
    IReadOnlyList<MachineOeeReportDto> Machines);

public record WorkOrderOeeReportDto(
    int WorkOrderId,
    string OrderNumber,
    int MachineId,
    string MachineCode,
    string ProductName,
    int TargetQuantity,
    int ProducedQuantity,
    int ScrapQuantity,
    decimal CompletionPercentage,
    OeeMetricsDto Metrics);

public record ShiftOeeBreakdownDto(
    int ShiftId,
    string ShiftCode,
    string ShiftName,
    DateOnly Date,
    DateTime WindowStartUtc,
    DateTime WindowEndUtc,
    OeeMetricsDto Metrics,
    int DowntimeEventCount);
