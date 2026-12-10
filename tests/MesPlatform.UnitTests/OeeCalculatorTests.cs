using FluentAssertions;
using MesPlatform.Application.Services;

namespace MesPlatform.UnitTests;

public class OeeCalculatorTests
{
    [Fact]
    public void Calculate_StandardRealisticScenario_ReturnsExactMetrics()
    {
        // 8h planned (28800s), 7h actual run (25200s), 1h unplanned downtime (3600s)
        // Ideal cycle time = 10s, Good = 2000, Scrap = 100 (Total = 2100)
        // A = 25200 / 28800 = 87.50%
        // P = (10 * 2100) / 25200 = 83.3333...% -> 83.33%
        // Q = 2000 / 2100 = 95.2380...% -> 95.24%
        // OEE = A * P * Q = 20000 / 28800 = 69.4444...% -> 69.44%
        var result = OeeCalculator.Calculate(
            plannedTimeSeconds: 28800,
            actualRunTimeSeconds: 25200,
            idealCycleTimeSeconds: 10m,
            goodCount: 2000,
            scrapCount: 100,
            unplannedDowntimeSeconds: 3600,
            plannedDowntimeSeconds: 0);

        result.AvailabilityPercent.Should().Be(87.50m);
        result.PerformancePercent.Should().Be(83.33m);
        result.QualityPercent.Should().Be(95.24m);
        result.OeePercent.Should().Be(69.44m);
        result.PlannedTimeSeconds.Should().Be(28800);
        result.ActualRunTimeSeconds.Should().Be(25200);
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
            plannedTimeSeconds: 3600,
            actualRunTimeSeconds: 3600,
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
            plannedTimeSeconds: 0,
            actualRunTimeSeconds: 0,
            idealCycleTimeSeconds: 10m,
            goodCount: 100,
            scrapCount: 0);

        result.AvailabilityPercent.Should().Be(0m);
        result.PerformancePercent.Should().Be(0m);
        result.QualityPercent.Should().Be(100.00m);
        result.OeePercent.Should().Be(0m);
    }

    [Fact]
    public void Calculate_ZeroActualRunTime_ReturnsZeroPerformanceAndOee()
    {
        var result = OeeCalculator.Calculate(
            plannedTimeSeconds: 3600,
            actualRunTimeSeconds: 0,
            idealCycleTimeSeconds: 10m,
            goodCount: 50,
            scrapCount: 0,
            unplannedDowntimeSeconds: 3600);

        result.AvailabilityPercent.Should().Be(0m);
        result.PerformancePercent.Should().Be(0m);
        result.QualityPercent.Should().Be(100.00m);
        result.OeePercent.Should().Be(0m);
    }

    [Fact]
    public void Calculate_ZeroTotalProduction_ReturnsZeroQualityPerformanceAndOee()
    {
        var result = OeeCalculator.Calculate(
            plannedTimeSeconds: 3600,
            actualRunTimeSeconds: 3600,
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
        // Ideal time for 500 parts at 10s = 5000s, actual run time = 3600s -> raw P = 138.89%, capped at 100%
        var result = OeeCalculator.Calculate(
            plannedTimeSeconds: 3600,
            actualRunTimeSeconds: 3600,
            idealCycleTimeSeconds: 10m,
            goodCount: 500,
            scrapCount: 0);

        result.PerformancePercent.Should().Be(100.00m);
        result.OeePercent.Should().Be(100.00m);
    }

    [Fact]
    public void Calculate_ActualRuntimeExceedsPlannedTime_CapsAvailabilityAt100Percent()
    {
        var result = OeeCalculator.Calculate(
            plannedTimeSeconds: 3600,
            actualRunTimeSeconds: 4200,
            idealCycleTimeSeconds: 10m,
            goodCount: 420,
            scrapCount: 0);

        result.AvailabilityPercent.Should().Be(100.00m);
        result.PerformancePercent.Should().Be(100.00m);
        result.QualityPercent.Should().Be(100.00m);
        result.OeePercent.Should().Be(100.00m);
    }

    [Fact]
    public void Calculate_NegativeInputs_ClampsSafelyToZero()
    {
        var result = OeeCalculator.Calculate(
            plannedTimeSeconds: -100,
            actualRunTimeSeconds: -50,
            idealCycleTimeSeconds: -5m,
            goodCount: -10,
            scrapCount: -3,
            unplannedDowntimeSeconds: -20,
            plannedDowntimeSeconds: -10);

        result.AvailabilityPercent.Should().Be(0m);
        result.PerformancePercent.Should().Be(0m);
        result.QualityPercent.Should().Be(0m);
        result.OeePercent.Should().Be(0m);
        result.PlannedTimeSeconds.Should().Be(0);
        result.ActualRunTimeSeconds.Should().Be(0);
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
            plannedTimeSeconds: 3600,
            actualRunTimeSeconds: 3600,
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
