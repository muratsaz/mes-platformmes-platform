using FluentAssertions;
using MesPlatform.Application.Services;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using MesPlatform.UnitTests.Helpers;

namespace MesPlatform.UnitTests;

public class ShiftOeeTests
{
    [Fact]
    public async Task GetShiftBreakdownAsync_FullDay_ReturnsThreeShiftsWithExactWindowsIsolatedTelemetryAndClippedDowntime()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context, includeSecondLine: false);

        var targetDate = new DateOnly(2026, 6, 15);
        // Set clock past all 3 shifts of 2026-06-15 (including V2 which ends at 2026-06-16 00:00 UTC)
        var dateTime = new FakeDateTimeProvider
        {
            UtcNow = new DateTime(2026, 6, 16, 2, 0, 0, DateTimeKind.Utc)
        };

        // 1) Planned downtime inside V3 (00:00 - 08:00): 02:00 -> 03:00 = 3600s planned
        context.DowntimeEvents.Add(new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            ShiftId = seed.ShiftV3.Id,
            DowntimeReasonId = seed.PlannedReason.Id,
            StartedAtUtc = new DateTime(2026, 6, 15, 2, 0, 0, DateTimeKind.Utc),
            EndedAtUtc = new DateTime(2026, 6, 15, 3, 0, 0, DateTimeKind.Utc)
        });

        // 2) Unplanned downtime crossing V1 (08:00 - 16:00) -> V2 (16:00 - 00:00+1) boundary:
        //    15:30 -> 16:30 => 1800s clipped to V1, 1800s clipped to V2
        context.DowntimeEvents.Add(new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            ShiftId = seed.ShiftV1.Id,
            DowntimeReasonId = seed.UnplannedReason.Id,
            StartedAtUtc = new DateTime(2026, 6, 15, 15, 30, 0, DateTimeKind.Utc),
            EndedAtUtc = new DateTime(2026, 6, 15, 16, 30, 0, DateTimeKind.Utc)
        });

        // Telemetry isolated to each shift window + one outside target date (must be ignored)
        context.MachineTelemetries.AddRange(
            // V3: 04:00 UTC -> Good 2000, Scrap 100 (Total 2100)
            new MachineTelemetry
            {
                MachineId = seed.Machine1.Id,
                Timestamp = new DateTime(2026, 6, 15, 4, 0, 0, DateTimeKind.Utc),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 62m,
                GoodCountDelta = 2000,
                ScrapCountDelta = 100
            },
            // V1: 10:00 UTC -> Good 2200, Scrap 50 (Total 2250)
            new MachineTelemetry
            {
                MachineId = seed.Machine1.Id,
                Timestamp = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 64m,
                GoodCountDelta = 2200,
                ScrapCountDelta = 50
            },
            // V2: 20:00 UTC -> Good 1800, Scrap 200 (Total 2000)
            new MachineTelemetry
            {
                MachineId = seed.Machine1.Id,
                Timestamp = new DateTime(2026, 6, 15, 20, 0, 0, DateTimeKind.Utc),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 63m,
                GoodCountDelta = 1800,
                ScrapCountDelta = 200
            },
            // Outside targetDate (next day 01:00 UTC) -> ignored
            new MachineTelemetry
            {
                MachineId = seed.Machine1.Id,
                Timestamp = new DateTime(2026, 6, 16, 1, 0, 0, DateTimeKind.Utc),
                Status = MachineStatus.Running,
                Speed = 60m,
                Temperature = 63m,
                GoodCountDelta = 999,
                ScrapCountDelta = 99
            });

        await context.SaveChangesAsync();

        var service = new OeeService(context, FakeCurrentUserService.Admin(seed.AdminUser.Id), dateTime);
        var breakdowns = await service.GetShiftBreakdownAsync(date: targetDate, machineId: seed.Machine1.Id);

        breakdowns.Should().HaveCount(3);
        breakdowns.Select(b => b.ShiftCode).Should().ContainInOrder("V3", "V1", "V2");

        // V3: 2026-06-15 00:00 -> 08:00 (28800s), 3600s planned downtime => PlannedTime = 25200s, ActualRunTime = 25200s
        var v3 = breakdowns.Single(b => b.ShiftCode == "V3");
        v3.WindowStartUtc.Should().Be(new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc));
        v3.WindowEndUtc.Should().Be(new DateTime(2026, 6, 15, 8, 0, 0, DateTimeKind.Utc));
        v3.DowntimeEventCount.Should().Be(1);
        v3.Metrics.PlannedDowntimeSeconds.Should().Be(3600);
        v3.Metrics.UnplannedDowntimeSeconds.Should().Be(0);
        v3.Metrics.PlannedTimeSeconds.Should().Be(25200);
        v3.Metrics.ActualRunTimeSeconds.Should().Be(25200);
        v3.Metrics.GoodCount.Should().Be(2000);
        v3.Metrics.ScrapCount.Should().Be(100);
        v3.Metrics.AvailabilityPercent.Should().Be(100.00m);

        // V1: 2026-06-15 08:00 -> 16:00 (28800s), 1800s clipped unplanned downtime => ActualRunTime = 27000s
        var v1 = breakdowns.Single(b => b.ShiftCode == "V1");
        v1.WindowStartUtc.Should().Be(new DateTime(2026, 6, 15, 8, 0, 0, DateTimeKind.Utc));
        v1.WindowEndUtc.Should().Be(new DateTime(2026, 6, 15, 16, 0, 0, DateTimeKind.Utc));
        v1.DowntimeEventCount.Should().Be(1);
        v1.Metrics.PlannedDowntimeSeconds.Should().Be(0);
        v1.Metrics.UnplannedDowntimeSeconds.Should().Be(1800);
        v1.Metrics.PlannedTimeSeconds.Should().Be(28800);
        v1.Metrics.ActualRunTimeSeconds.Should().Be(27000);
        v1.Metrics.GoodCount.Should().Be(2200);
        v1.Metrics.ScrapCount.Should().Be(50);
        v1.Metrics.AvailabilityPercent.Should().Be(93.75m);

        // V2 (CrossesMidnight = true): 2026-06-15 16:00 -> 2026-06-16 00:00 (28800s), 1800s clipped unplanned downtime
        var v2 = breakdowns.Single(b => b.ShiftCode == "V2");
        v2.WindowStartUtc.Should().Be(new DateTime(2026, 6, 15, 16, 0, 0, DateTimeKind.Utc));
        v2.WindowEndUtc.Should().Be(new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc));
        v2.DowntimeEventCount.Should().Be(1);
        v2.Metrics.PlannedDowntimeSeconds.Should().Be(0);
        v2.Metrics.UnplannedDowntimeSeconds.Should().Be(1800);
        v2.Metrics.PlannedTimeSeconds.Should().Be(28800);
        v2.Metrics.ActualRunTimeSeconds.Should().Be(27000);
        v2.Metrics.GoodCount.Should().Be(1800);
        v2.Metrics.ScrapCount.Should().Be(200);
        v2.Metrics.AvailabilityPercent.Should().Be(93.75m);
    }

    [Fact]
    public async Task GetShiftBreakdownAsync_MidDay_TruncatesActiveShiftToNowAndReturnsZeroForFutureShift()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context, includeSecondLine: false);

        var targetDate = new DateOnly(2026, 6, 15);
        // 12:00 UTC -> V3 complete (8h), V1 in progress (4h = 14400s), V2 future (0s)
        var dateTime = new FakeDateTimeProvider
        {
            UtcNow = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc)
        };

        context.MachineTelemetries.Add(new MachineTelemetry
        {
            MachineId = seed.Machine1.Id,
            Timestamp = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc),
            Status = MachineStatus.Running,
            Speed = 60m,
            Temperature = 65m,
            GoodCountDelta = 1440,
            ScrapCountDelta = 0
        });
        await context.SaveChangesAsync();

        var service = new OeeService(context, FakeCurrentUserService.Admin(seed.AdminUser.Id), dateTime);
        var breakdowns = await service.GetShiftBreakdownAsync(date: targetDate, machineId: seed.Machine1.Id);

        var v3 = breakdowns.Single(b => b.ShiftCode == "V3");
        var v1 = breakdowns.Single(b => b.ShiftCode == "V1");
        var v2 = breakdowns.Single(b => b.ShiftCode == "V2");

        v3.Metrics.PlannedTimeSeconds.Should().Be(28800);
        v1.Metrics.PlannedTimeSeconds.Should().Be(14400);
        v1.Metrics.OeePercent.Should().Be(100.00m);
        v2.Metrics.PlannedTimeSeconds.Should().Be(0);
        v2.Metrics.OeePercent.Should().Be(0m);
        v2.DowntimeEventCount.Should().Be(0);
    }
}
