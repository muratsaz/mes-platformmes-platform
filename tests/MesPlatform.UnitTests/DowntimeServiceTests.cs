using FluentAssertions;
using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.DTOs.Downtimes;
using MesPlatform.Application.Services;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using MesPlatform.UnitTests.Helpers;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.UnitTests;

public class DowntimeServiceTests
{
    [Fact]
    public async Task ProcessStatusTransition_RunningToDown_OpensDowntimeAndResolvesDayAndMidnightCrossingShifts()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var service = new DowntimeService(context, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        // 1) Daytime shift (08:00 - 16:00) at 10:30 UTC
        var dayTimestamp = new DateTime(2026, 6, 15, 10, 30, 0, DateTimeKind.Utc);
        var dayDowntime = await service.ProcessStatusTransitionAsync(
            seed.Machine1,
            MachineStatus.Running,
            MachineStatus.Down,
            activeWorkOrderId: null,
            dayTimestamp);

        dayDowntime.Should().NotBeNull();
        dayDowntime!.MachineId.Should().Be(seed.Machine1.Id);
        dayDowntime.ShiftId.Should().Be(seed.DayShift.Id);
        dayDowntime.StartedAtUtc.Should().Be(dayTimestamp);
        dayDowntime.EndedAtUtc.Should().BeNull();

        // 2) Midnight-crossing shift (22:00 - 06:00) at 02:15 UTC on Machine2
        var nightTimestamp = new DateTime(2026, 6, 16, 2, 15, 0, DateTimeKind.Utc);
        var nightDowntime = await service.ProcessStatusTransitionAsync(
            seed.Machine2!,
            MachineStatus.Running,
            MachineStatus.Down,
            activeWorkOrderId: null,
            nightTimestamp);

        nightDowntime.Should().NotBeNull();
        nightDowntime!.ShiftId.Should().Be(seed.NightShift.Id);
        nightDowntime.EndedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task ProcessStatusTransition_DownToDown_DoesNotCreateDuplicateOpenDowntime()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var service = new DowntimeService(context, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        var firstTime = new DateTime(2026, 6, 15, 9, 0, 0, DateTimeKind.Utc);
        var secondTime = firstTime.AddMinutes(5);

        var first = await service.ProcessStatusTransitionAsync(
            seed.Machine1,
            MachineStatus.Running,
            MachineStatus.Down,
            null,
            firstTime);

        var second = await service.ProcessStatusTransitionAsync(
            seed.Machine1,
            MachineStatus.Down,
            MachineStatus.Down,
            null,
            secondTime);

        second.Should().NotBeNull();
        second!.Id.Should().Be(first!.Id);

        var openCount = await context.DowntimeEvents
            .CountAsync(d => d.MachineId == seed.Machine1.Id && d.EndedAtUtc == null);
        openCount.Should().Be(1);
    }

    [Fact]
    public async Task ProcessStatusTransition_DownToRunning_ClosesOpenDowntimeAndComputesExactDurationSeconds()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var service = new DowntimeService(context, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        var startUtc = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc);
        var endUtc = startUtc.AddMinutes(12).AddSeconds(35); // 755 seconds

        await service.ProcessStatusTransitionAsync(
            seed.Machine1,
            MachineStatus.Running,
            MachineStatus.Down,
            null,
            startUtc);

        var closed = await service.ProcessStatusTransitionAsync(
            seed.Machine1,
            MachineStatus.Down,
            MachineStatus.Running,
            null,
            endUtc);

        closed.Should().NotBeNull();
        closed!.EndedAtUtc.Should().Be(endUtc);
        closed.DurationSeconds.Should().Be(755);
    }

    [Fact]
    public async Task AssignReasonAsync_AuthorizedOperator_AssignsReasonNotesAndAssignedByUserId()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);

        var downtime = new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            ShiftId = seed.DayShift.Id,
            StartedAtUtc = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Utc)
        };
        context.DowntimeEvents.Add(downtime);
        await context.SaveChangesAsync();

        var operatorUser = FakeCurrentUserService.Operator(seed.OperatorUser.Id, seed.Line1.Id);
        var service = new DowntimeService(context, operatorUser);

        var dto = await service.AssignReasonAsync(
            downtime.Id,
            new AssignDowntimeReasonRequest(seed.UnplannedReason.Id, "  Spindle bearing overheated  "));

        dto.DowntimeReasonId.Should().Be(seed.UnplannedReason.Id);
        dto.DowntimeReasonCode.Should().Be(seed.UnplannedReason.Code);
        dto.Notes.Should().Be("Spindle bearing overheated");
        dto.AssignedByUserId.Should().Be(seed.OperatorUser.Id);
        dto.AssignedByUsername.Should().Be(seed.OperatorUser.Username);
    }

    [Fact]
    public async Task AssignReasonAsync_OperatorOnAnotherLine_ThrowsForbiddenException()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context, includeSecondLine: true);

        var line2Downtime = new DowntimeEvent
        {
            MachineId = seed.Machine2!.Id,
            ShiftId = seed.DayShift.Id,
            StartedAtUtc = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Utc)
        };
        context.DowntimeEvents.Add(line2Downtime);
        await context.SaveChangesAsync();

        var line1Operator = FakeCurrentUserService.Operator(seed.OperatorUser.Id, seed.Line1.Id);
        var service = new DowntimeService(context, line1Operator);

        var act = () => service.AssignReasonAsync(
            line2Downtime.Id,
            new AssignDowntimeReasonRequest(seed.UnplannedReason.Id, "Unauthorized attempt"));

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task AssignReasonAsync_UnknownDowntimeReasonId_ThrowsNotFoundException()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);

        var downtime = new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            StartedAtUtc = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Utc)
        };
        context.DowntimeEvents.Add(downtime);
        await context.SaveChangesAsync();

        var service = new DowntimeService(context, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        var act = () => service.AssignReasonAsync(
            downtime.Id,
            new AssignDowntimeReasonRequest(DowntimeReasonId: 999999, Notes: "Invalid reason"));

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
