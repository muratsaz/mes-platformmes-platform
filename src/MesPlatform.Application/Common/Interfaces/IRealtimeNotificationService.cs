using MesPlatform.Application.DTOs.Telemetry;
using MesPlatform.Domain.Enums;

namespace MesPlatform.Application.Common.Interfaces;

public interface IRealtimeNotificationService
{
    Task BroadcastTelemetryAsync(
        MachineLiveStateDto state,
        CancellationToken cancellationToken = default);

    Task BroadcastMachineStatusChangedAsync(
        int machineId,
        string machineCode,
        int productionLineId,
        int plantId,
        MachineStatus oldStatus,
        MachineStatus newStatus,
        DateTime changedAtUtc,
        CancellationToken cancellationToken = default);

    Task BroadcastAlertAsync(
        object alertPayload,
        int machineId,
        int productionLineId,
        int plantId,
        CancellationToken cancellationToken = default);

    Task BroadcastAlertUpdatedAsync(
        object alertPayload,
        int machineId,
        int productionLineId,
        int plantId,
        CancellationToken cancellationToken = default);

    Task BroadcastDowntimeEventAsync(
        object downtimePayload,
        int machineId,
        int productionLineId,
        int plantId,
        CancellationToken cancellationToken = default);
}
