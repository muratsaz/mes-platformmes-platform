using FluentAssertions;
using MesPlatform.Domain.Services;

namespace MesPlatform.UnitTests;

public class OeeCalculatorTests
{
    [Fact]
    public void Calculate_StandardRealisticScenario_ReturnsExactMetrics()
    {
        // 8h window (28800s), 0s planned downtime, 1h unplanned downtime (3600s) -> OperatingTime = 25200s
        // Ideal cycle time = 10s, Good = 2000, Scrap = 100 (Total = 2100)
        // A = 25200 / 28800 = 87.50%
        // P = (10 * 2100) / 25200 = 83.3333...% -> 83.33%
        // Q = 2000 / 2100 = 95.2380...% -> 95.24%
        // OEE = A * P * Q = 20000 / 28800 = 69.4444...% -> 69.44%
        var result = OeeCalculator.Calculate(
            totalWindowSeconds: 28800,
            plannedDowntimeSeconds: 0,
            unplannedDowntimeSeconds: 3600,
            idealCycleTimeSeconds: 10m,
            goodCount: 2000,
            scrapCount: 100);

        result.AvailabilityPercent.Should().Be(87.50m);
        result.PerformancePercent.Should().Be(83.33m);
        result.QualityPercent.Should().Be(95.24m);
        result.OeePercent.Should().Be(69.44m);
        result.PlannedProductionTimeSeconds.Should().Be(28800);
        result.OperatingTimeSeconds.Should().Be(25200);
        result.UnplannedDowntimeSeconds.Should().Be(3600);
        result.PlannedDowntimeSeconds.Should().Be(0);
        result.GoodCount.Should().Be(2000);
        result.ScrapCount.Should().Be(100);
        result.TotalCount.Should().Be(2100);
    }

    [Fact]
    public void Calculate_PerfectProduction_Returns100PercentOee()
    {
        var result = OeeCalculator.Calculate(
            totalWindowSeconds: 3600,
            plannedDowntimeSeconds: 0,
            unplannedDowntimeSeconds: 0,
            idealCycleTimeSeconds: 6m,
            goodCount: 600,
            scrapCount: 0);

        result.AvailabilityPercent.Should().Be(100.00m);
        result.PerformancePercent.Should().Be(100.00m);
        result.QualityPercent.Should().Be(100.00m);
        result.OeePercent.Should().Be(100.00m);
    }

    [Fact]
    public void Calculate_ZeroPlannedTime_ReturnsZeroOeeWithoutDivideByZero()
    {
        var result = OeeCalculator.Calculate(
            totalWindowSeconds: 3600,
            plannedDowntimeSeconds: 3600,
            unplannedDowntimeSeconds: 0,
            idealCycleTimeSeconds: 10m,
            goodCount: 100,
            scrapCount: 0);

        result.PlannedProductionTimeSeconds.Should().Be(0);
        result.OperatingTimeSeconds.Should().Be(0);
        result.AvailabilityPercent.Should().Be(0m);
        result.PerformancePercent.Should().Be(0m);
        result.QualityPercent.Should().Be(100.00m);
        result.OeePercent.Should().Be(0m);
    }

    [Fact]
    public void Calculate_ZeroOperatingTime_ReturnsZeroAvailabilityPerformanceAndOee()
    {
        var result = OeeCalculator.Calculate(
            totalWindowSeconds: 3600,
            plannedDowntimeSeconds: 0,
            unplannedDowntimeSeconds: 3600,
            idealCycleTimeSeconds: 10m,
            goodCount: 50,
            scrapCount: 0);

        result.PlannedProductionTimeSeconds.Should().Be(3600);
        result.OperatingTimeSeconds.Should().Be(0);
        result.AvailabilityPercent.Should().Be(0m);
        result.PerformancePercent.Should().Be(0m);
        result.QualityPercent.Should().Be(100.00m);
        result.OeePercent.Should().Be(0m);
    }

    [Fact]
    public void Calculate_ZeroTotalProduction_ReturnsZeroQualityPerformanceAndOee()
    {
        var result = OeeCalculator.Calculate(
            totalWindowSeconds: 3600,
            plannedDowntimeSeconds: 0,
            unplannedDowntimeSeconds: 0,
            idealCycleTimeSeconds: 10m,
            goodCount: 0,
            scrapCount: 0);

        result.AvailabilityPercent.Should().Be(100.00m);
        result.PerformancePercent.Should().Be(0m);
        result.QualityPercent.Should().Be(0m);
        result.OeePercent.Should().Be(0m);
        result.TotalCount.Should().Be(0);
    }

    [Fact]
    public void Calculate_FasterThanIdealCycleTime_CapsPerformanceAt100Percent()
    {
        // Ideal time for 500 parts at 10s = 5000s, operating time = 3600s -> raw P = 138.89%, clamped to 100%
        var result = OeeCalculator.Calculate(
            totalWindowSeconds: 3600,
            plannedDowntimeSeconds: 0,
            unplannedDowntimeSeconds: 0,
            idealCycleTimeSeconds: 10m,
            goodCount: 500,
            scrapCount: 0);

        result.PerformancePercent.Should().Be(100.00m);
        result.OeePercent.Should().Be(100.00m);
    }

    [Fact]
    public void Calculate_PlannedVsUnplannedDowntime_PlannedReducesPlannedProductionTimeRatherThanAvailability()
    {
        // Planned downtime (600s out of 3600s): PlannedProductionTime = 3000s, OperatingTime = 3000s => Availability = 100%
        var withPlannedDowntime = OeeCalculator.Calculate(
            totalWindowSeconds: 3600,
            plannedDowntimeSeconds: 600,
            unplannedDowntimeSeconds: 0,
            idealCycleTimeSeconds: 10m,
            goodCount: 300,
            scrapCount: 0);

        // Unplanned downtime (600s out of 3600s): PlannedProductionTime = 3600s, OperatingTime = 3000s => Availability = 83.33%
        var withUnplannedDowntime = OeeCalculator.Calculate(
            totalWindowSeconds: 3600,
            plannedDowntimeSeconds: 0,
            unplannedDowntimeSeconds: 600,
            idealCycleTimeSeconds: 10m,
            goodCount: 300,
            scrapCount: 0);

        withPlannedDowntime.PlannedProductionTimeSeconds.Should().Be(3000);
        withPlannedDowntime.OperatingTimeSeconds.Should().Be(3000);
        withPlannedDowntime.AvailabilityPercent.Should().Be(100.00m);
        withPlannedDowntime.OeePercent.Should().Be(100.00m);

        withUnplannedDowntime.PlannedProductionTimeSeconds.Should().Be(3600);
        withUnplannedDowntime.OperatingTimeSeconds.Should().Be(3000);
        withUnplannedDowntime.AvailabilityPercent.Should().Be(83.33m);
        withUnplannedDowntime.OeePercent.Should().Be(83.33m);
    }

    [Fact]
    public void Calculate_NegativeInputs_ClampsSafelyToZero()
    {
        var result = OeeCalculator.Calculate(
            totalWindowSeconds: -100,
            plannedDowntimeSeconds: -10,
            unplannedDowntimeSeconds: -20,
            idealCycleTimeSeconds: -5m,
            goodCount: -10,
            scrapCount: -3);

        result.AvailabilityPercent.Should().Be(0m);
        result.PerformancePercent.Should().Be(0m);
        result.QualityPercent.Should().Be(0m);
        result.OeePercent.Should().Be(0m);
        result.PlannedProductionTimeSeconds.Should().Be(0);
        result.OperatingTimeSeconds.Should().Be(0);
        result.UnplannedDowntimeSeconds.Should().Be(0);
        result.PlannedDowntimeSeconds.Should().Be(0);
        result.GoodCount.Should().Be(0);
        result.ScrapCount.Should().Be(0);
        result.TotalCount.Should().Be(0);
    }

    [Fact]
    public void Calculate_HighScrapRate_ReducesQualityAndOeeProportionally()
    {
        // A = 100%, P = 100% (360 total * 10s / 3600s), Q = 270 / 360 = 75%, OEE = 75%
        var result = OeeCalculator.Calculate(
            totalWindowSeconds: 3600,
            plannedDowntimeSeconds: 0,
            unplannedDowntimeSeconds: 0,
            idealCycleTimeSeconds: 10m,
            goodCount: 270,
            scrapCount: 90);

        result.AvailabilityPercent.Should().Be(100.00m);
        result.PerformancePercent.Should().Be(100.00m);
        result.QualityPercent.Should().Be(75.00m);
        result.OeePercent.Should().Be(75.00m);
        result.TotalCount.Should().Be(360);
    }
}
