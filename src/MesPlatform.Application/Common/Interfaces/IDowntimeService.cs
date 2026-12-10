using MesPlatform.Application.DTOs.Downtimes;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;

namespace MesPlatform.Application.Common.Interfaces;

public interface IDowntimeService
{
    Task<DowntimeEvent?> ProcessStatusTransitionAsync(
        Machine machine,
        MachineStatus previousStatus,
        MachineStatus newStatus,
        int? activeWorkOrderId,
        DateTime timestampUtc,
        CancellationToken ct = default);

    Task<IReadOnlyList<DowntimeEventDto>> GetAllAsync(
        int? machineId = null,
        int? productionLineId = null,
        bool? onlyOpen = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default);

    Task<DowntimeEventDto> GetByIdAsync(int id, CancellationToken ct = default);

    Task<DowntimeEventDto> AssignReasonAsync(
        int id,
        AssignDowntimeReasonRequest request,
        CancellationToken ct = default);
}
