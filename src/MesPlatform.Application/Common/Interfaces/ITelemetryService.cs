using MesPlatform.Application.DTOs.Telemetry;

namespace MesPlatform.Application.Common.Interfaces;

public interface ITelemetryService
{
    Task<MachineLiveStateDto> IngestAsync(
        TelemetryIngestRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MachineLiveStateDto>> IngestBatchAsync(
        BatchTelemetryIngestRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MachineLiveStateDto>> GetLiveStatesAsync(
        int? plantId = null,
        int? productionLineId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TelemetryPointDto>> GetMachineHistoryAsync(
        int machineId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        int limit = 100,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SimulatorMachineInfoDto>> GetSimulatorMachinesAsync(
        CancellationToken cancellationToken = default);
}
