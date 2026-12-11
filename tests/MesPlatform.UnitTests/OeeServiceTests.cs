using FluentAssertions;
using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Services;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using MesPlatform.UnitTests.Helpers;

namespace MesPlatform.UnitTests;

public class OeeServiceTests
{
    [Fact]
    public async Task GetMachineOeeAsync_SeparatesPlannedVsUnplannedDowntimeAndClampsOverlappingEventsToWindow()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);

        // Query window: 10:00 to 12:00 (2 hours = 7200s)
        var fromUtc = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

        // 1) Planned downtime overlapping window start: 09:30 -> 10:20 => clamped to 10:00 -> 10:20 (1200s planned)
        context.DowntimeEvents.Add(new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            DowntimeReasonId = seed.PlannedReason.Id,
            StartedAtUtc = fromUtc.AddMinutes(-30),
            EndedAtUtc = fromUtc.AddMinutes(20)
        });

        // 2) Unplanned downtime overlapping window end: 11:45 -> 12:30 => clamped to 11:45 -> 12:00 (900s unplanned)
        context.DowntimeEvents.Add(new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            DowntimeReasonId = seed.UnplannedReason.Id,
            StartedAtUtc = toUtc.AddMinutes(-15),
            EndedAtUtc = toUtc.AddMinutes(30)
        });

        // 3) Unassigned downtime fully inside window: 11:00 -> 11:05 (300s unplanned)
        context.DowntimeEvents.Add(new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            DowntimeReasonId = null,
            StartedAtUtc = fromUtc.AddMinutes(60),
            EndedAtUtc = fromUtc.AddMinutes(65)
        });

        // Telemetry inside window: 400 good, 20 scrap (total = 420), Machine1.IdealCycleTimeSeconds = 10s
        context.MachineTelemetries.AddRange(
            new MachineTelemetry
            {
                MachineId = seed.Machine1.Id,
                Timestamp = fromUtc.AddMinutes(30),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 65m,
                GoodCountDelta = 250,
                ScrapCountDelta = 10
            },
            new MachineTelemetry
            {
                MachineId = seed.Machine1.Id,
                Timestamp = fromUtc.AddMinutes(90),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 66m,
                GoodCountDelta = 150,
                ScrapCountDelta = 10
            },
            // Outside window -> must be ignored
            new MachineTelemetry
            {
                MachineId = seed.Machine1.Id,
                Timestamp = fromUtc.AddMinutes(-5),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 65m,
                GoodCountDelta = 999,
                ScrapCountDelta = 99
            });

        await context.SaveChangesAsync();

        var service = new OeeService(context, FakeCurrentUserService.Admin(seed.AdminUser.Id), new FakeDateTimeProvider());
        var report = await service.GetMachineOeeAsync(seed.Machine1.Id, fromUtc, toUtc);

        // Total window = 7200s
        // Planned downtime = 1200s => PlannedTime = 6000s
        // Unplanned downtime = 900s + 300s = 1200s => ActualRunTime = 4800s
        // Availability = 4800 / 6000 = 80.00%
        // Performance = (10 * 420) / 4800 = 4200 / 4800 = 87.50%
        // Quality = 400 / 420 = 95.24% (0.95238095...)
        // OEE = 0.80 * 0.875 * (400 / 420) = 4000 / 6000 = 66.67%
        report.MachineId.Should().Be(seed.Machine1.Id);
        report.Metrics.PlannedDowntimeSeconds.Should().Be(1200);
        report.Metrics.UnplannedDowntimeSeconds.Should().Be(1200);
        report.Metrics.PlannedTimeSeconds.Should().Be(6000);
        report.Metrics.ActualRunTimeSeconds.Should().Be(4800);
        report.Metrics.GoodCount.Should().Be(400);
        report.Metrics.ScrapCount.Should().Be(20);
        report.Metrics.TotalCount.Should().Be(420);
        report.Metrics.AvailabilityPercent.Should().Be(80.00m);
        report.Metrics.PerformancePercent.Should().Be(87.50m);
        report.Metrics.QualityPercent.Should().Be(95.24m);
        report.Metrics.OeePercent.Should().Be(66.67m);
    }

    [Fact]
    public async Task GetMachineOeeAsync_OperatorCrossLine_ThrowsForbiddenException()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context, includeSecondLine: true);

        var line1Operator = FakeCurrentUserService.Operator(seed.OperatorUser.Id, seed.Line1.Id);
        var service = new OeeService(context, line1Operator, new FakeDateTimeProvider());

        var fromUtc = new DateTime(2026, 6, 15, 8, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 6, 15, 16, 0, 0, DateTimeKind.Utc);

        var act = () => service.GetMachineOeeAsync(seed.Machine2!.Id, fromUtc, toUtc);

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task GetMachinesOeeBatchAsync_ExcludesInactiveMachinesAndCalculatesAccurateMetrics()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);

        var inactiveMachine = new Machine
        {
            ProductionLineId = seed.Line1.Id,
            Code = "MCH-INACTIVE",
            Name = "Inactive Press",
            MachineType = "Press",
            IdealCycleTimeSeconds = 10m,
            MaxTemperatureThreshold = 80m,
            MinSpeedThreshold = 50m,
            MaxDowntimeAlertMinutes = 15,
            Status = MachineStatus.Idle,
            IsActive = false
        };
        context.Machines.Add(inactiveMachine);
        await context.SaveChangesAsync();

        // 1-hour window = 3600s
        var fromUtc = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc);
        var toUtc = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Utc);

        // Machine1: 600s planned downtime, 300s unplanned downtime => PlannedTime = 3000s, ActualRunTime = 2700s
        // Availability = 2700 / 3000 = 90.00%
        context.DowntimeEvents.AddRange(
            new DowntimeEvent
            {
                MachineId = seed.Machine1.Id,
                DowntimeReasonId = seed.PlannedReason.Id,
                StartedAtUtc = fromUtc.AddMinutes(5),
                EndedAtUtc = fromUtc.AddMinutes(15)
            },
            new DowntimeEvent
            {
                MachineId = seed.Machine1.Id,
                DowntimeReasonId = seed.UnplannedReason.Id,
                StartedAtUtc = fromUtc.AddMinutes(40),
                EndedAtUtc = fromUtc.AddMinutes(45)
            });

        // Machine1: 216 good, 24 scrap (total = 240), IdealCycleTimeSeconds = 10s
        // Performance = (10 * 240) / 2700 = 2400 / 2700 = 88.89%
        // Quality = 216 / 240 = 90.00%
        // OEE = 0.90 * (2400 / 2700) * 0.90 = 2160 / 3000 = 72.00%
        context.MachineTelemetries.AddRange(
            new MachineTelemetry
            {
                MachineId = seed.Machine1.Id,
                Timestamp = fromUtc.AddMinutes(25),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 65m,
                GoodCountDelta = 216,
                ScrapCountDelta = 24
            },
            new MachineTelemetry
            {
                MachineId = inactiveMachine.Id,
                Timestamp = fromUtc.AddMinutes(25),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 65m,
                GoodCountDelta = 500,
                ScrapCountDelta = 0
            });
        await context.SaveChangesAsync();

        var service = new OeeService(context, FakeCurrentUserService.Admin(seed.AdminUser.Id), new FakeDateTimeProvider());
        var reports = await service.GetMachinesOeeBatchAsync(fromUtc, toUtc);

        reports.Should().NotContain(r => r.MachineId == inactiveMachine.Id);
        reports.Should().Contain(r => r.MachineId == seed.Machine1.Id);
        var report = reports.Single(r => r.MachineId == seed.Machine1.Id);
        report.MachineId.Should().Be(seed.Machine1.Id);
        report.MachineCode.Should().Be(seed.Machine1.Code);
        report.ProductionLineName.Should().Be(seed.Line1.Name);
        report.Metrics.PlannedDowntimeSeconds.Should().Be(600);
        report.Metrics.UnplannedDowntimeSeconds.Should().Be(300);
        report.Metrics.PlannedTimeSeconds.Should().Be(3000);
        report.Metrics.ActualRunTimeSeconds.Should().Be(2700);
        report.Metrics.GoodCount.Should().Be(216);
        report.Metrics.ScrapCount.Should().Be(24);
        report.Metrics.AvailabilityPercent.Should().Be(90.00m);
        report.Metrics.PerformancePercent.Should().Be(88.89m);
        report.Metrics.QualityPercent.Should().Be(90.00m);
        report.Metrics.OeePercent.Should().Be(72.00m);
    }
}
