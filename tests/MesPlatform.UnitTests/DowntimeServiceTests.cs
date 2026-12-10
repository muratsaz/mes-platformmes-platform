using FluentAssertions;
using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Downtimes;
using MesPlatform.Application.Services;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using MesPlatform.UnitTests.Helpers;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace MesPlatform.UnitTests;

public class DowntimeServiceTests
{
    [Fact]
    public async Task ProcessStatusTransition_RunningToDown_OpensDowntimeResolvesShiftsAndBroadcasts()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var dateTime = new FakeDateTimeProvider();
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new DowntimeService(
            context,
            FakeCurrentUserService.Admin(seed.AdminUser.Id),
            dateTime,
            realtimeMock.Object);

        // 1) V1 shift (08:00 - 16:00, CrossesMidnight = false) at 10:30 UTC
        var v1Timestamp = new DateTime(2026, 6, 15, 10, 30, 0, DateTimeKind.Utc);
        var v1Downtime = await service.ProcessStatusTransitionAsync(
            seed.Machine1,
            MachineStatus.Running,
            MachineStatus.Down,
            activeWorkOrderId: null,
            v1Timestamp);

        v1Downtime.Should().NotBeNull();
        v1Downtime!.MachineId.Should().Be(seed.Machine1.Id);
        v1Downtime.ShiftId.Should().Be(seed.ShiftV1.Id);
        v1Downtime.StartedAtUtc.Should().Be(v1Timestamp);
        v1Downtime.EndedAtUtc.Should().BeNull();

        // 2) V2 shift (16:00 - 00:00, CrossesMidnight = true) at 22:15 UTC on Machine2
        var v2Timestamp = new DateTime(2026, 6, 15, 22, 15, 0, DateTimeKind.Utc);
        var v2Downtime = await service.ProcessStatusTransitionAsync(
            seed.Machine2!,
            MachineStatus.Running,
            MachineStatus.Down,
            activeWorkOrderId: null,
            v2Timestamp);

        v2Downtime.Should().NotBeNull();
        v2Downtime!.ShiftId.Should().Be(seed.ShiftV2.Id);
        v2Downtime.EndedAtUtc.Should().BeNull();

        realtimeMock.Verify(
            r => r.BroadcastDowntimeEventAsync(
                It.IsAny<object>(),
                seed.Machine1.Id,
                seed.Line1.Id,
                seed.Plant.Id,
                It.IsAny<CancellationToken>()),
            Times.Once);

        realtimeMock.Verify(
            r => r.BroadcastDowntimeEventAsync(
                It.IsAny<object>(),
                seed.Machine2!.Id,
                seed.Line2!.Id,
                seed.Plant.Id,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessStatusTransition_DownToDown_DoesNotCreateDuplicateOpenDowntime()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var dateTime = new FakeDateTimeProvider();
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new DowntimeService(
            context,
            FakeCurrentUserService.Admin(seed.AdminUser.Id),
            dateTime,
            realtimeMock.Object);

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

        realtimeMock.Verify(
            r => r.BroadcastDowntimeEventAsync(
                It.IsAny<object>(),
                seed.Machine1.Id,
                seed.Line1.Id,
                seed.Plant.Id,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessStatusTransition_DownToRunning_ClosesOpenDowntimeComputesDurationAndBroadcasts()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var dateTime = new FakeDateTimeProvider();
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new DowntimeService(
            context,
            FakeCurrentUserService.Admin(seed.AdminUser.Id),
            dateTime,
            realtimeMock.Object);

        var startUtc = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc);
        var endUtc = startUtc.AddMinutes(12).AddSeconds(35); // 755 seconds
        dateTime.UtcNow = endUtc;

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

        // Once on open, once on close
        realtimeMock.Verify(
            r => r.BroadcastDowntimeEventAsync(
                It.IsAny<object>(),
                seed.Machine1.Id,
                seed.Line1.Id,
                seed.Plant.Id,
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task AssignReasonAsync_AuthorizedOperator_AssignsReasonNotesAssignedByAndBroadcasts()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var dateTime = new FakeDateTimeProvider();
        var realtimeMock = new Mock<IRealtimeNotificationService>();

        var downtime = new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            ShiftId = seed.ShiftV1.Id,
            StartedAtUtc = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Utc)
        };
        context.DowntimeEvents.Add(downtime);
        await context.SaveChangesAsync();

        var operatorUser = FakeCurrentUserService.Operator(seed.OperatorUser.Id, seed.Line1.Id);
        var service = new DowntimeService(context, operatorUser, dateTime, realtimeMock.Object);

        var dto = await service.AssignReasonAsync(
            downtime.Id,
            new AssignDowntimeReasonRequest(seed.UnplannedReason.Id, "  Spindle bearing overheated  "));

        dto.DowntimeReasonId.Should().Be(seed.UnplannedReason.Id);
        dto.DowntimeReasonCode.Should().Be(seed.UnplannedReason.Code);
        dto.Notes.Should().Be("Spindle bearing overheated");
        dto.AssignedByUserId.Should().Be(seed.OperatorUser.Id);
        dto.AssignedByUsername.Should().Be(seed.OperatorUser.Username);

        realtimeMock.Verify(
            r => r.BroadcastDowntimeEventAsync(
                It.IsAny<object>(),
                seed.Machine1.Id,
                seed.Line1.Id,
                seed.Plant.Id,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task AssignReasonAsync_OperatorOnAnotherLine_ThrowsForbiddenException()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context, includeSecondLine: true);
        var dateTime = new FakeDateTimeProvider();
        var realtimeMock = new Mock<IRealtimeNotificationService>();

        var line2Downtime = new DowntimeEvent
        {
            MachineId = seed.Machine2!.Id,
            ShiftId = seed.ShiftV1.Id,
            StartedAtUtc = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Utc)
        };
        context.DowntimeEvents.Add(line2Downtime);
        await context.SaveChangesAsync();

        var line1Operator = FakeCurrentUserService.Operator(seed.OperatorUser.Id, seed.Line1.Id);
        var service = new DowntimeService(context, line1Operator, dateTime, realtimeMock.Object);

        var act = () => service.AssignReasonAsync(
            line2Downtime.Id,
            new AssignDowntimeReasonRequest(seed.UnplannedReason.Id, "Unauthorized attempt"));

        await act.Should().ThrowAsync<ForbiddenException>();
        realtimeMock.Verify(
            r => r.BroadcastDowntimeEventAsync(
                It.IsAny<object>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task AssignReasonAsync_UnknownDowntimeReasonId_ThrowsNotFoundException()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var dateTime = new FakeDateTimeProvider();
        var realtimeMock = new Mock<IRealtimeNotificationService>();

        var downtime = new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            StartedAtUtc = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Utc)
        };
        context.DowntimeEvents.Add(downtime);
        await context.SaveChangesAsync();

        var service = new DowntimeService(
            context,
            FakeCurrentUserService.Admin(seed.AdminUser.Id),
            dateTime,
            realtimeMock.Object);

        var act = () => service.AssignReasonAsync(
            downtime.Id,
            new AssignDowntimeReasonRequest(DowntimeReasonId: 999999, Notes: "Invalid reason"));

        await act.Should().ThrowAsync<NotFoundException>();
        realtimeMock.Verify(
            r => r.BroadcastDowntimeEventAsync(
                It.IsAny<object>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
