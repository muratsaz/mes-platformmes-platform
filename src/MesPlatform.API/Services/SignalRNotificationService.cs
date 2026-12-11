using MesPlatform.API.Hubs;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Telemetry;
using MesPlatform.Domain.Enums;
using Microsoft.AspNetCore.SignalR;

namespace MesPlatform.API.Services;

public sealed class SignalRNotificationService : IRealtimeNotificationService
{
    private readonly IHubContext<FactoryHub> _hubContext;

    public SignalRNotificationService(IHubContext<FactoryHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task BroadcastTelemetryAsync(
        MachineLiveStateDto state,
        CancellationToken cancellationToken = default)
    {
        var groups = BuildGroups(state.PlantId, state.ProductionLineId, state.MachineId);
        return _hubContext.Clients
            .Groups(groups)
            .SendAsync("TelemetryReceived", state, cancellationToken);
    }

    public Task BroadcastMachineStatusChangedAsync(
        int machineId,
        string machineCode,
        int productionLineId,
        int plantId,
        MachineStatus oldStatus,
        MachineStatus newStatus,
        DateTime changedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var groups = BuildGroups(plantId, productionLineId, machineId);
        var payload = new
        {
            machineId,
            machineCode,
            productionLineId,
            plantId,
            oldStatus,
            newStatus,
            changedAtUtc
        };

        return _hubContext.Clients
            .Groups(groups)
            .SendAsync("MachineStatusChanged", payload, cancellationToken);
    }

    public Task BroadcastAlertAsync(
        object alertPayload,
        int machineId,
        int productionLineId,
        int plantId,
        CancellationToken cancellationToken = default)
    {
        var groups = BuildGroups(plantId, productionLineId, machineId);
        return _hubContext.Clients
            .Groups(groups)
            .SendAsync("AlertCreated", alertPayload, cancellationToken);
    }

    public Task BroadcastAlertUpdatedAsync(
        object alertPayload,
        int machineId,
        int productionLineId,
        int plantId,
        CancellationToken cancellationToken = default)
    {
        var groups = BuildGroups(plantId, productionLineId, machineId);
        return _hubContext.Clients
            .Groups(groups)
            .SendAsync("AlertUpdated", alertPayload, cancellationToken);
    }

    public Task BroadcastDowntimeEventAsync(
        object downtimePayload,
        int machineId,
        int productionLineId,
        int plantId,
        CancellationToken cancellationToken = default)
    {
        var groups = BuildGroups(plantId, productionLineId, machineId);
        return _hubContext.Clients
            .Groups(groups)
            .SendAsync("DowntimeUpdated", downtimePayload, cancellationToken);
    }

    private static IReadOnlyList<string> BuildGroups(int plantId, int productionLineId, int machineId)
        => ["all-machines", $"plant-{plantId}", $"line-{productionLineId}", $"machine-{machineId}"];
}
