using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Oee;
using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using DomainOeeCalculator = MesPlatform.Domain.Services.OeeCalculator;

namespace MesPlatform.Application.Services;

public class OeeService : IOeeService
{
    private const int DefaultWindowHours = 8;

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public OeeService(
        IApplicationDbContext context,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime)
    {
        _context = context;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    public async Task<MachineOeeReportDto> GetMachineOeeAsync(
        int machineId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        var (windowStart, windowEnd) = ResolveWindow(fromUtc, toUtc);

        var machine = await _context.Machines
            .AsNoTracking()
            .Include(m => m.ProductionLine)
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Id == machineId, ct)
            ?? throw new NotFoundException(nameof(Machine), machineId);

        EnforceOperatorLineAccess(machine.ProductionLineId);

        var metrics = await CalculateMachineMetricsAsync(machine, windowStart, windowEnd, ct);

        return new MachineOeeReportDto(
            machine.Id,
            machine.Code,
            machine.Name,
            machine.ProductionLineId,
            machine.ProductionLine.Name,
            windowStart,
            windowEnd,
            metrics);
    }

    public async Task<IReadOnlyList<MachineOeeReportDto>> GetMachinesOeeBatchAsync(
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        int? plantId = null,
        int? productionLineId = null,
        CancellationToken ct = default)
    {
        var (windowStart, windowEnd) = ResolveWindow(fromUtc, toUtc);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue)
        {
            var assignedLineId = _currentUser.AssignedProductionLineId.Value;

            if (productionLineId.HasValue && productionLineId.Value != assignedLineId)
            {
                throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki OEE raporlarına erişebilir.");
            }

            productionLineId = assignedLineId;
        }

        var machinesQuery = _context.Machines
            .AsNoTracking()
            .Include(m => m.ProductionLine)
            .Where(m => !m.IsDeleted && m.IsActive);

        if (plantId.HasValue)
        {
            machinesQuery = machinesQuery.Where(m => m.ProductionLine.PlantId == plantId.Value);
        }

        if (productionLineId.HasValue)
        {
            machinesQuery = machinesQuery.Where(m => m.ProductionLineId == productionLineId.Value);
        }

        var machines = await machinesQuery
            .OrderBy(m => m.Code)
            .ToListAsync(ct);

        var (machineReports, _) = await CalculateMultiMachineOeeAsync(
            machines,
            lineNameOverride: null,
            windowStart,
            windowEnd,
            ct);

        return machineReports;
    }

    public async Task<LineOeeReportDto> GetLineOeeAsync(
        int productionLineId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        var (windowStart, windowEnd) = ResolveWindow(fromUtc, toUtc);

        var line = await _context.ProductionLines
            .AsNoTracking()
            .Include(l => l.Machines.Where(m => !m.IsDeleted && m.IsActive))
            .FirstOrDefaultAsync(l => !l.IsDeleted && l.Id == productionLineId, ct)
            ?? throw new NotFoundException(nameof(ProductionLine), productionLineId);

        EnforceOperatorLineAccess(line.Id);

        var machines = line.Machines.OrderBy(m => m.Code, StringComparer.OrdinalIgnoreCase).ToList();
        var (machineReports, aggregatedMetrics) = await CalculateMultiMachineOeeAsync(
            machines,
            line.Name,
            windowStart,
            windowEnd,
            ct);

        return new LineOeeReportDto(
            line.Id,
            line.Code,
            line.Name,
            windowStart,
            windowEnd,
            aggregatedMetrics,
            machineReports);
    }

    public async Task<WorkOrderOeeReportDto> GetWorkOrderOeeAsync(
        int workOrderId,
        CancellationToken ct = default)
    {
        var workOrder = await _context.WorkOrders
            .AsNoTracking()
            .Include(w => w.Machine)
            .FirstOrDefaultAsync(w => !w.IsDeleted && w.Id == workOrderId, ct)
            ?? throw new NotFoundException(nameof(WorkOrder), workOrderId);

        EnforceOperatorLineAccess(workOrder.Machine.ProductionLineId);

        var windowStart = workOrder.ActualStartUtc ?? workOrder.PlannedStartUtc;
        var windowEnd = workOrder.ActualEndUtc ?? _dateTime.UtcNow;
        if (windowEnd < windowStart)
        {
            windowEnd = windowStart;
        }

        var (plannedDowntimeSeconds, unplannedDowntimeSeconds) = await CalculateDowntimeSecondsAsync(
            workOrder.MachineId,
            windowStart,
            windowEnd,
            ct);

        var totalWindowSeconds = Math.Max(0.0, (windowEnd - windowStart).TotalSeconds);

        var domainResult = DomainOeeCalculator.Calculate(
            totalWindowSeconds,
            plannedDowntimeSeconds,
            unplannedDowntimeSeconds,
            workOrder.Machine.IdealCycleTimeSeconds,
            workOrder.ProducedQuantity,
            workOrder.ScrapQuantity);

        var metrics = OeeCalculator.ToDto(domainResult);

        var completionPercentage = workOrder.TargetQuantity > 0
            ? Math.Round((decimal)workOrder.ProducedQuantity / workOrder.TargetQuantity * 100m, 2)
            : 0m;

        return new WorkOrderOeeReportDto(
            workOrder.Id,
            workOrder.OrderNumber,
            workOrder.MachineId,
            workOrder.Machine.Code,
            workOrder.ProductName,
            workOrder.TargetQuantity,
            workOrder.ProducedQuantity,
            workOrder.ScrapQuantity,
            completionPercentage,
            metrics);
    }

    public async Task<IReadOnlyList<ShiftOeeBreakdownDto>> GetShiftBreakdownAsync(
        DateOnly? date = null,
        int? plantId = null,
        int? productionLineId = null,
        int? machineId = null,
        CancellationToken ct = default)
    {
        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue)
        {
            var assignedLineId = _currentUser.AssignedProductionLineId.Value;

            if (productionLineId.HasValue && productionLineId.Value != assignedLineId)
            {
                throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki OEE raporlarına erişebilir.");
            }

            if (machineId.HasValue)
            {
                var machineLineId = await _context.Machines
                    .AsNoTracking()
                    .Where(m => !m.IsDeleted && m.Id == machineId.Value)
                    .Select(m => (int?)m.ProductionLineId)
                    .FirstOrDefaultAsync(ct);

                if (machineLineId.HasValue && machineLineId.Value != assignedLineId)
                {
                    throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki makinelerin OEE raporlarına erişebilir.");
                }
            }

            productionLineId = assignedLineId;
        }

        var nowUtc = _dateTime.UtcNow;
        var targetDate = date ?? DateOnly.FromDateTime(nowUtc);

        var shifts = await _context.Shifts
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.IsActive)
            .OrderBy(s => s.StartTime)
            .ToListAsync(ct);

        var machinesQuery = _context.Machines
            .AsNoTracking()
            .Include(m => m.ProductionLine)
            .Where(m => !m.IsDeleted && m.IsActive);

        if (plantId.HasValue)
        {
            machinesQuery = machinesQuery.Where(m => m.ProductionLine.PlantId == plantId.Value);
        }

        if (productionLineId.HasValue)
        {
            machinesQuery = machinesQuery.Where(m => m.ProductionLineId == productionLineId.Value);
        }

        if (machineId.HasValue)
        {
            machinesQuery = machinesQuery.Where(m => m.Id == machineId.Value);
        }

        var machines = await machinesQuery.ToListAsync(ct);
        var machineIds = machines.Select(m => m.Id).ToList();

        var results = new List<ShiftOeeBreakdownDto>(shifts.Count);

        foreach (var shift in shifts)
        {
            var windowStartUtc = targetDate.ToDateTime(shift.StartTime, DateTimeKind.Utc);
            var windowEndUtc = shift.CrossesMidnight
                ? targetDate.AddDays(1).ToDateTime(shift.EndTime, DateTimeKind.Utc)
                : targetDate.ToDateTime(shift.EndTime, DateTimeKind.Utc);

            if (machines.Count == 0 || windowStartUtc >= nowUtc)
            {
                results.Add(new ShiftOeeBreakdownDto(
                    shift.Id,
                    shift.Code,
                    shift.Name,
                    targetDate,
                    windowStartUtc,
                    windowEndUtc,
                    OeeCalculator.Calculate(0, 0, 0, 0, 0),
                    0));
                continue;
            }

            var effectiveEndUtc = windowEndUtc > nowUtc ? nowUtc : windowEndUtc;

            var (_, aggregatedMetrics) = await CalculateMultiMachineOeeAsync(
                machines,
                null,
                windowStartUtc,
                effectiveEndUtc,
                ct);

            var downtimeCount = await _context.DowntimeEvents
                .AsNoTracking()
                .CountAsync(
                    d => !d.IsDeleted
                        && machineIds.Contains(d.MachineId)
                        && d.StartedAtUtc < effectiveEndUtc
                        && (d.EndedAtUtc == null || d.EndedAtUtc > windowStartUtc),
                    ct);

            results.Add(new ShiftOeeBreakdownDto(
                shift.Id,
                shift.Code,
                shift.Name,
                targetDate,
                windowStartUtc,
                windowEndUtc,
                aggregatedMetrics,
                downtimeCount));
        }

        return results;
    }

    private async Task<OeeMetricsDto> CalculateMachineMetricsAsync(
        Machine machine,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct)
    {
        var counts = await _context.MachineTelemetries
            .AsNoTracking()
            .Where(t => t.MachineId == machine.Id && t.Timestamp >= fromUtc && t.Timestamp <= toUtc)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Good = g.Sum(t => t.GoodCountDelta),
                Scrap = g.Sum(t => t.ScrapCountDelta)
            })
            .FirstOrDefaultAsync(ct);

        var goodCount = counts?.Good ?? 0;
        var scrapCount = counts?.Scrap ?? 0;

        var (plannedDowntimeSeconds, unplannedDowntimeSeconds) = await CalculateDowntimeSecondsAsync(
            machine.Id,
            fromUtc,
            toUtc,
            ct);

        var totalWindowSeconds = Math.Max(0.0, (toUtc - fromUtc).TotalSeconds);

        var domainResult = DomainOeeCalculator.Calculate(
            totalWindowSeconds,
            plannedDowntimeSeconds,
            unplannedDowntimeSeconds,
            machine.IdealCycleTimeSeconds,
            goodCount,
            scrapCount);

        return OeeCalculator.ToDto(domainResult);
    }

    private async Task<(IReadOnlyList<MachineOeeReportDto> MachineReports, OeeMetricsDto Aggregated)> CalculateMultiMachineOeeAsync(
        IReadOnlyList<Machine> machines,
        string? lineNameOverride,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct)
    {
        if (machines.Count == 0)
        {
            return (Array.Empty<MachineOeeReportDto>(), OeeCalculator.Calculate(0, 0, 0, 0, 0));
        }

        var machineIds = machines.Select(m => m.Id).ToList();

        var telemetryCounts = await _context.MachineTelemetries
            .AsNoTracking()
            .Where(t => machineIds.Contains(t.MachineId) && t.Timestamp >= fromUtc && t.Timestamp <= toUtc)
            .GroupBy(t => t.MachineId)
            .Select(g => new
            {
                MachineId = g.Key,
                Good = g.Sum(t => t.GoodCountDelta),
                Scrap = g.Sum(t => t.ScrapCountDelta)
            })
            .ToDictionaryAsync(x => x.MachineId, ct);

        var downtimes = await _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.DowntimeReason)
            .Where(d => !d.IsDeleted
                && machineIds.Contains(d.MachineId)
                && d.StartedAtUtc < toUtc
                && (d.EndedAtUtc == null || d.EndedAtUtc > fromUtc))
            .ToListAsync(ct);

        var downtimesByMachine = downtimes
            .GroupBy(d => d.MachineId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var totalWindowSeconds = Math.Max(0.0, (toUtc - fromUtc).TotalSeconds);
        var machineReports = new List<MachineOeeReportDto>(machines.Count);

        double sumPlannedTime = 0;
        double sumActualRunTime = 0;
        double sumUnplannedDowntime = 0;
        double sumPlannedDowntime = 0;
        int sumGood = 0;
        int sumScrap = 0;
        decimal sumIdealProductionSeconds = 0;

        foreach (var machine in machines)
        {
            var good = telemetryCounts.TryGetValue(machine.Id, out var tc) ? tc.Good : 0;
            var scrap = tc is not null ? tc.Scrap : 0;

            double plannedDowntime = 0;
            double unplannedDowntime = 0;

            if (downtimesByMachine.TryGetValue(machine.Id, out var machineDowntimes))
            {
                (plannedDowntime, unplannedDowntime) = SumClampedDowntimes(machineDowntimes, fromUtc, toUtc);
            }

            var domainResult = DomainOeeCalculator.Calculate(
                totalWindowSeconds,
                plannedDowntime,
                unplannedDowntime,
                machine.IdealCycleTimeSeconds,
                good,
                scrap);

            var metrics = OeeCalculator.ToDto(domainResult);

            machineReports.Add(new MachineOeeReportDto(
                machine.Id,
                machine.Code,
                machine.Name,
                machine.ProductionLineId,
                lineNameOverride ?? machine.ProductionLine?.Name ?? string.Empty,
                fromUtc,
                toUtc,
                metrics));

            sumPlannedTime += domainResult.PlannedProductionTimeSeconds;
            sumActualRunTime += domainResult.OperatingTimeSeconds;
            sumUnplannedDowntime += unplannedDowntime;
            sumPlannedDowntime += plannedDowntime;
            sumGood += good;
            sumScrap += scrap;
            sumIdealProductionSeconds += machine.IdealCycleTimeSeconds * (good + scrap);
        }

        var sumTotal = sumGood + sumScrap;
        var effectiveIdealCycleTime = sumTotal > 0
            ? sumIdealProductionSeconds / sumTotal
            : 0m;

        var aggregated = OeeCalculator.Calculate(
            sumPlannedTime,
            sumActualRunTime,
            effectiveIdealCycleTime,
            sumGood,
            sumScrap,
            sumUnplannedDowntime,
            sumPlannedDowntime);

        return (machineReports, aggregated);
    }

    private async Task<(double PlannedDowntimeSeconds, double UnplannedDowntimeSeconds)> CalculateDowntimeSecondsAsync(
        int machineId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct)
    {
        var downtimes = await _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.DowntimeReason)
            .Where(d => !d.IsDeleted
                && d.MachineId == machineId
                && d.StartedAtUtc < toUtc
                && (d.EndedAtUtc == null || d.EndedAtUtc > fromUtc))
            .ToListAsync(ct);

        return SumClampedDowntimes(downtimes, fromUtc, toUtc);
    }

    private static (double PlannedDowntimeSeconds, double UnplannedDowntimeSeconds) SumClampedDowntimes(
        IEnumerable<DowntimeEvent> downtimes,
        DateTime fromUtc,
        DateTime toUtc)
    {
        double planned = 0;
        double unplanned = 0;

        foreach (var dt in downtimes)
        {
            var clampedStart = dt.StartedAtUtc < fromUtc ? fromUtc : dt.StartedAtUtc;
            var rawEnd = dt.EndedAtUtc ?? toUtc;
            var clampedEnd = rawEnd > toUtc ? toUtc : rawEnd;

            var seconds = Math.Max(0.0, (clampedEnd - clampedStart).TotalSeconds);

            if (dt.DowntimeReason?.IsPlanned == true)
            {
                planned += seconds;
            }
            else
            {
                unplanned += seconds;
            }
        }

        return (planned, unplanned);
    }

    private (DateTime FromUtc, DateTime ToUtc) ResolveWindow(DateTime? fromUtc, DateTime? toUtc)
    {
        var end = toUtc ?? _dateTime.UtcNow;
        var start = fromUtc ?? end.AddHours(-DefaultWindowHours);

        if (start >= end)
        {
            throw new BusinessRuleException("Başlangıç zamanı bitiş zamanından küçük olmalıdır.");
        }

        return (start, end);
    }

    private void EnforceOperatorLineAccess(int productionLineId)
    {
        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && productionLineId != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki OEE raporlarına erişebilir.");
        }
    }
}
