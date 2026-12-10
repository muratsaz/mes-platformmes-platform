using FluentAssertions;
using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Telemetry;
using MesPlatform.Application.Services;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using MesPlatform.UnitTests.Helpers;
using Moq;

namespace MesPlatform.UnitTests;

public class AlertServiceTests
{
    [Fact]
    public async Task EvaluateTelemetryAsync_HighTemperatureWarning_CreatesWarningAlertAndBroadcasts()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new AlertService(context, realtimeMock.Object, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        // MaxTemperatureThreshold = 80 -> Warning when > 80 and < 88
        var request = new TelemetryIngestRequest(
            MachineId: seed.Machine1.Id,
            Status: MachineStatus.Running,
            Speed: 60m,
            Temperature: 85m,
            GoodCountDelta: 1,
            ScrapCountDelta: 0);

        var alerts = await service.EvaluateTelemetryAsync(
            seed.Machine1,
            MachineStatus.Running,
            request,
            DateTime.UtcNow);

        alerts.Should().ContainSingle();
        alerts[0].AlertType.Should().Be(AlertType.HighTemperature);
        alerts[0].Severity.Should().Be(AlertSeverity.Warning);
        alerts[0].Status.Should().Be(AlertStatus.Active);

        realtimeMock.Verify(
            r => r.BroadcastAlertAsync(
                It.IsAny<object>(),
                seed.Machine1.Id,
                seed.Line1.Id,
                seed.Plant.Id,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task EvaluateTelemetryAsync_HighTemperatureCritical_CreatesCriticalAlertAndBroadcasts()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new AlertService(context, realtimeMock.Object, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        // MaxTemperatureThreshold = 80 -> Critical when >= 88 (80 * 1.10)
        var request = new TelemetryIngestRequest(
            MachineId: seed.Machine1.Id,
            Status: MachineStatus.Running,
            Speed: 60m,
            Temperature: 88m,
            GoodCountDelta: 1,
            ScrapCountDelta: 0);

        var alerts = await service.EvaluateTelemetryAsync(
            seed.Machine1,
            MachineStatus.Running,
            request,
            DateTime.UtcNow);

        alerts.Should().ContainSingle();
        alerts[0].AlertType.Should().Be(AlertType.HighTemperature);
        alerts[0].Severity.Should().Be(AlertSeverity.Critical);

        realtimeMock.Verify(
            r => r.BroadcastAlertAsync(
                It.IsAny<object>(),
                seed.Machine1.Id,
                seed.Line1.Id,
                seed.Plant.Id,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task EvaluateTelemetryAsync_LowSpeedWhileRunning_CreatesWarningAlert()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new AlertService(context, realtimeMock.Object, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        // MinSpeedThreshold = 50 -> LowSpeed when Running and Speed < 50
        var request = new TelemetryIngestRequest(
            MachineId: seed.Machine1.Id,
            Status: MachineStatus.Running,
            Speed: 35m,
            Temperature: 60m,
            GoodCountDelta: 1,
            ScrapCountDelta: 0);

        var alerts = await service.EvaluateTelemetryAsync(
            seed.Machine1,
            MachineStatus.Running,
            request,
            DateTime.UtcNow);

        alerts.Should().ContainSingle();
        alerts[0].AlertType.Should().Be(AlertType.LowSpeed);
        alerts[0].Severity.Should().Be(AlertSeverity.Warning);
    }

    [Theory]
    [InlineData(MachineStatus.Down)]
    [InlineData(MachineStatus.Idle)]
    public async Task EvaluateTelemetryAsync_LowSpeedWhenDownOrIdle_DoesNotTriggerLowSpeedAlert(MachineStatus status)
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new AlertService(context, realtimeMock.Object, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        var request = new TelemetryIngestRequest(
            MachineId: seed.Machine1.Id,
            Status: status,
            Speed: 0m,
            Temperature: 40m,
            GoodCountDelta: 0,
            ScrapCountDelta: 0);

        var alerts = await service.EvaluateTelemetryAsync(
            seed.Machine1,
            previousStatus: status, // Avoid MachineFault transition
            request,
            DateTime.UtcNow);

        alerts.Should().NotContain(a => a.AlertType == AlertType.LowSpeed);
    }

    [Fact]
    public async Task EvaluateTelemetryAsync_TransitionToDown_CreatesCriticalMachineFaultAlert()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new AlertService(context, realtimeMock.Object, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        var request = new TelemetryIngestRequest(
            MachineId: seed.Machine1.Id,
            Status: MachineStatus.Down,
            Speed: 0m,
            Temperature: 55m,
            GoodCountDelta: 0,
            ScrapCountDelta: 0);

        var alerts = await service.EvaluateTelemetryAsync(
            seed.Machine1,
            MachineStatus.Running,
            request,
            DateTime.UtcNow);

        alerts.Should().ContainSingle();
        alerts[0].AlertType.Should().Be(AlertType.MachineFault);
        alerts[0].Severity.Should().Be(AlertSeverity.Critical);
    }

    [Fact]
    public async Task EvaluateTelemetryAsync_ExtendedDowntime_CreatesCriticalAlertWhenThresholdReached()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new AlertService(context, realtimeMock.Object, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        var nowUtc = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
        // Machine1.MaxDowntimeAlertMinutes = 15; open downtime started 20 minutes ago
        context.DowntimeEvents.Add(new DowntimeEvent
        {
            MachineId = seed.Machine1.Id,
            StartedAtUtc = nowUtc.AddMinutes(-20),
            EndedAtUtc = null
        });
        await context.SaveChangesAsync();

        var request = new TelemetryIngestRequest(
            MachineId: seed.Machine1.Id,
            Status: MachineStatus.Down,
            Speed: 0m,
            Temperature: 45m,
            GoodCountDelta: 0,
            ScrapCountDelta: 0);

        var alerts = await service.EvaluateTelemetryAsync(
            seed.Machine1,
            MachineStatus.Down,
            request,
            nowUtc);

        alerts.Should().ContainSingle();
        alerts[0].AlertType.Should().Be(AlertType.ExtendedDowntime);
        alerts[0].Severity.Should().Be(AlertSeverity.Critical);
        alerts[0].TriggeredValue.Should().Be(20m);
        alerts[0].ThresholdValue.Should().Be(15m);
    }

    [Theory]
    [InlineData(AlertStatus.Active)]
    [InlineData(AlertStatus.Acknowledged)]
    public async Task EvaluateTelemetryAsync_ExistingActiveOrAcknowledgedAlertOfSameType_SuppressesDuplicate(
        AlertStatus existingStatus)
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new AlertService(context, realtimeMock.Object, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        context.Alerts.Add(new Alert
        {
            MachineId = seed.Machine1.Id,
            AlertType = AlertType.HighTemperature,
            Severity = AlertSeverity.Warning,
            Status = existingStatus,
            Title = "Existing High Temp",
            Message = "Already open"
        });
        await context.SaveChangesAsync();

        var request = new TelemetryIngestRequest(
            MachineId: seed.Machine1.Id,
            Status: MachineStatus.Running,
            Speed: 65m,
            Temperature: 92m,
            GoodCountDelta: 1,
            ScrapCountDelta: 0);

        var alerts = await service.EvaluateTelemetryAsync(
            seed.Machine1,
            MachineStatus.Running,
            request,
            DateTime.UtcNow);

        alerts.Should().BeEmpty();
        realtimeMock.Verify(
            r => r.BroadcastAlertAsync(
                It.IsAny<object>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task AcknowledgeAndResolve_ValidAndInvalidTransitions_EnforcesStateMachineRules()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context);
        var realtimeMock = new Mock<IRealtimeNotificationService>();
        var service = new AlertService(context, realtimeMock.Object, FakeCurrentUserService.Admin(seed.AdminUser.Id));

        var alert = new Alert
        {
            MachineId = seed.Machine1.Id,
            AlertType = AlertType.HighTemperature,
            Severity = AlertSeverity.Warning,
            Status = AlertStatus.Active,
            Title = "High Temp",
            Message = "Temp exceeded"
        };
        context.Alerts.Add(alert);
        await context.SaveChangesAsync();

        // Active -> Acknowledged
        var acked = await service.AcknowledgeAsync(alert.Id);
        acked.Status.Should().Be(AlertStatus.Acknowledged);
        acked.AcknowledgedByUserId.Should().Be(seed.AdminUser.Id);
        acked.AcknowledgedAtUtc.Should().NotBeNull();

        // Acknowledged -> Acknowledged (invalid repeat)
        var repeatAck = () => service.AcknowledgeAsync(alert.Id);
        await repeatAck.Should().ThrowAsync<BusinessRuleException>();

        // Acknowledged -> Resolved
        var resolved = await service.ResolveAsync(alert.Id);
        resolved.Status.Should().Be(AlertStatus.Resolved);
        resolved.ResolvedByUserId.Should().Be(seed.AdminUser.Id);
        resolved.ResolvedAtUtc.Should().NotBeNull();

        // Resolved -> Acknowledged (invalid)
        var ackAfterResolve = () => service.AcknowledgeAsync(alert.Id);
        await ackAfterResolve.Should().ThrowAsync<BusinessRuleException>();

        // Resolved -> Resolved (invalid repeat)
        var repeatResolve = () => service.ResolveAsync(alert.Id);
        await repeatResolve.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task AcknowledgeAsync_OperatorCrossLine_ThrowsForbiddenException()
    {
        await using var context = TestHelpers.CreateDbContext();
        var seed = await TestHelpers.SeedBasicFactoryAsync(context, includeSecondLine: true);
        var realtimeMock = new Mock<IRealtimeNotificationService>();

        var line2Alert = new Alert
        {
            MachineId = seed.Machine2!.Id,
            AlertType = AlertType.MachineFault,
            Severity = AlertSeverity.Critical,
            Status = AlertStatus.Active,
            Title = "Line 2 Fault",
            Message = "Machine 2 down"
        };
        context.Alerts.Add(line2Alert);
        await context.SaveChangesAsync();

        var line1Operator = FakeCurrentUserService.Operator(seed.OperatorUser.Id, seed.Line1.Id);
        var service = new AlertService(context, realtimeMock.Object, line1Operator);

        var act = () => service.AcknowledgeAsync(line2Alert.Id);

        await act.Should().ThrowAsync<ForbiddenException>();
    }
}
