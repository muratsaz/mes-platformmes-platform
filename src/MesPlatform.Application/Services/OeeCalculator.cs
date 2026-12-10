using MesPlatform.Application.DTOs.Oee;
using MesPlatform.Domain.Services;
using DomainOeeCalculator = MesPlatform.Domain.Services.OeeCalculator;

namespace MesPlatform.Application.Services;

public static class OeeCalculator
{
    public static OeeMetricsDto Calculate(
        double plannedTimeSeconds,
        double actualRunTimeSeconds,
        decimal idealCycleTimeSeconds,
        int goodCount,
        int scrapCount,
        double unplannedDowntimeSeconds = 0,
        double plannedDowntimeSeconds = 0)
    {
        var safePlannedTime = Math.Max(0.0, plannedTimeSeconds);
        var safeActualRunTime = Math.Max(0.0, actualRunTimeSeconds);
        var safeUnplannedDowntime = Math.Max(0.0, unplannedDowntimeSeconds);
        var safePlannedDowntime = Math.Max(0.0, plannedDowntimeSeconds);

        var derivedUnplanned = Math.Max(0.0, safePlannedTime - safeActualRunTime);
        var effectiveTotalWindow = Math.Max(safePlannedTime, safeActualRunTime) + safePlannedDowntime;

        var result = DomainOeeCalculator.Calculate(
            effectiveTotalWindow,
            safePlannedDowntime,
            derivedUnplanned,
            idealCycleTimeSeconds,
            goodCount,
            scrapCount);

        return new OeeMetricsDto(
            AvailabilityPercent: result.AvailabilityPercent,
            PerformancePercent: result.PerformancePercent,
            QualityPercent: result.QualityPercent,
            OeePercent: result.OeePercent,
            PlannedTimeSeconds: Math.Round(safePlannedTime, 2),
            ActualRunTimeSeconds: Math.Round(safeActualRunTime, 2),
            UnplannedDowntimeSeconds: Math.Round(safeUnplannedDowntime, 2),
            PlannedDowntimeSeconds: Math.Round(safePlannedDowntime, 2),
            GoodCount: result.GoodCount,
            ScrapCount: result.ScrapCount,
            TotalCount: result.TotalCount);
    }

    public static OeeMetricsDto ToDto(OeeCalculationResult result) => new(
        AvailabilityPercent: result.AvailabilityPercent,
        PerformancePercent: result.PerformancePercent,
        QualityPercent: result.QualityPercent,
        OeePercent: result.OeePercent,
        PlannedTimeSeconds: Math.Round(result.PlannedProductionTimeSeconds, 2),
        ActualRunTimeSeconds: Math.Round(result.OperatingTimeSeconds, 2),
        UnplannedDowntimeSeconds: Math.Round(result.UnplannedDowntimeSeconds, 2),
        PlannedDowntimeSeconds: Math.Round(result.PlannedDowntimeSeconds, 2),
        GoodCount: result.GoodCount,
        ScrapCount: result.ScrapCount,
        TotalCount: result.TotalCount);
}
