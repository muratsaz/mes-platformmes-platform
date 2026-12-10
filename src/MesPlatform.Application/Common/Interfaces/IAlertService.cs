using MesPlatform.Application.DTOs.Alerts;
using MesPlatform.Application.DTOs.Telemetry;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;

namespace MesPlatform.Application.Common.Interfaces;

public interface IAlertService
{
    Task<IReadOnlyList<AlertDto>> EvaluateTelemetryAsync(
        Machine machine,
        MachineStatus previousStatus,
        TelemetryIngestRequest request,
        DateTime timestampUtc,
        CancellationToken ct = default);

    Task<IReadOnlyList<AlertDto>> EvaluateExtendedDowntimesAsync(CancellationToken ct = default);

    Task<IReadOnlyList<AlertDto>> GetAllAsync(
        int? machineId = null,
        AlertSeverity? severity = null,
        AlertStatus? status = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default);

    Task<AlertDto> AcknowledgeAsync(int id, CancellationToken ct = default);

    Task<AlertDto> ResolveAsync(int id, CancellationToken ct = default);
}
