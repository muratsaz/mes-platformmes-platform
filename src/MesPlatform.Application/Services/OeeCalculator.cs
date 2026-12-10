using MesPlatform.Application.DTOs.Oee;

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
        var safeGoodCount = Math.Max(0, goodCount);
        var safeScrapCount = Math.Max(0, scrapCount);
        var totalCount = safeGoodCount + safeScrapCount;

        var availability = safePlannedTime > 0
            ? Math.Clamp(safeActualRunTime / safePlannedTime, 0.0, 1.0)
            : 0.0;

        var performance = (safeActualRunTime > 0 && idealCycleTimeSeconds > 0 && totalCount > 0)
            ? Math.Clamp(((double)idealCycleTimeSeconds * totalCount) / safeActualRunTime, 0.0, 1.0)
            : 0.0;

        var quality = totalCount > 0
            ? Math.Clamp((double)safeGoodCount / totalCount, 0.0, 1.0)
            : 0.0;

        var oee = availability * performance * quality;

        return new OeeMetricsDto(
            AvailabilityPercent: Math.Round((decimal)(availability * 100.0), 2),
            PerformancePercent: Math.Round((decimal)(performance * 100.0), 2),
            QualityPercent: Math.Round((decimal)(quality * 100.0), 2),
            OeePercent: Math.Round((decimal)(oee * 100.0), 2),
            PlannedTimeSeconds: Math.Round(safePlannedTime, 2),
            ActualRunTimeSeconds: Math.Round(safeActualRunTime, 2),
            UnplannedDowntimeSeconds: Math.Round(safeUnplannedDowntime, 2),
            PlannedDowntimeSeconds: Math.Round(safePlannedDowntime, 2),
            GoodCount: safeGoodCount,
            ScrapCount: safeScrapCount,
            TotalCount: totalCount);
    }
}
