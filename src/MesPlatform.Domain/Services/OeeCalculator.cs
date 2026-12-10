namespace MesPlatform.Domain.Services;

public record OeeCalculationResult(
    double PlannedProductionTimeSeconds,
    double OperatingTimeSeconds,
    double UnplannedDowntimeSeconds,
    double PlannedDowntimeSeconds,
    int GoodCount,
    int ScrapCount,
    int TotalCount,
    double Availability,
    double Performance,
    double Quality,
    double Oee)
{
    public decimal AvailabilityPercent => Math.Round((decimal)(Availability * 100.0), 2);
    public decimal PerformancePercent => Math.Round((decimal)(Performance * 100.0), 2);
    public decimal QualityPercent => Math.Round((decimal)(Quality * 100.0), 2);
    public decimal OeePercent => Math.Round((decimal)(Oee * 100.0), 2);
}

public static class OeeCalculator
{
    public static OeeCalculationResult Calculate(
        double totalWindowSeconds,
        double plannedDowntimeSeconds,
        double unplannedDowntimeSeconds,
        decimal idealCycleTimeSeconds,
        int goodCount,
        int scrapCount)
    {
        var safeTotalWindow = Math.Max(0.0, totalWindowSeconds);
        var safePlannedDowntime = Math.Max(0.0, plannedDowntimeSeconds);
        var safeUnplannedDowntime = Math.Max(0.0, unplannedDowntimeSeconds);
        var safeIdealCycleTime = Math.Max(0m, idealCycleTimeSeconds);
        var safeGoodCount = Math.Max(0, goodCount);
        var safeScrapCount = Math.Max(0, scrapCount);

        var plannedProductionTime = Math.Max(0.0, safeTotalWindow - safePlannedDowntime);
        var operatingTime = Math.Max(0.0, plannedProductionTime - safeUnplannedDowntime);
        var totalCount = safeGoodCount + safeScrapCount;

        var availability = plannedProductionTime > 0
            ? Math.Clamp(operatingTime / plannedProductionTime, 0.0, 1.0)
            : 0.0;

        var performance = (operatingTime > 0 && safeIdealCycleTime > 0 && totalCount > 0)
            ? Math.Clamp(((double)safeIdealCycleTime * totalCount) / operatingTime, 0.0, 1.0)
            : 0.0;

        var quality = totalCount > 0
            ? Math.Clamp((double)safeGoodCount / totalCount, 0.0, 1.0)
            : 0.0;

        var oee = availability * performance * quality;

        return new OeeCalculationResult(
            PlannedProductionTimeSeconds: plannedProductionTime,
            OperatingTimeSeconds: operatingTime,
            UnplannedDowntimeSeconds: safeUnplannedDowntime,
            PlannedDowntimeSeconds: safePlannedDowntime,
            GoodCount: safeGoodCount,
            ScrapCount: safeScrapCount,
            TotalCount: totalCount,
            Availability: availability,
            Performance: performance,
            Quality: quality,
            Oee: oee);
    }
}
