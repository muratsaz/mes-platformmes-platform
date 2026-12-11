using MesPlatform.Application.DTOs.Oee;

namespace MesPlatform.Application.Common.Interfaces;

public interface IOeeService
{
    Task<MachineOeeReportDto> GetMachineOeeAsync(
        int machineId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<MachineOeeReportDto>> GetMachinesOeeBatchAsync(
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        int? plantId = null,
        int? productionLineId = null,
        CancellationToken ct = default);

    Task<LineOeeReportDto> GetLineOeeAsync(
        int productionLineId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default);

    Task<WorkOrderOeeReportDto> GetWorkOrderOeeAsync(
        int workOrderId,
        CancellationToken ct = default);

    Task<IReadOnlyList<ShiftOeeBreakdownDto>> GetShiftBreakdownAsync(
        DateOnly? date = null,
        int? plantId = null,
        int? productionLineId = null,
        int? machineId = null,
        CancellationToken ct = default);
}
