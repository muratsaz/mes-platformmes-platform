using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Oee;
using MesPlatform.Application.DTOs.Telemetry;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class TelemetryService : ITelemetryService
{
    private static readonly SemaphoreSlim WarmupLock = new(1, 1);

    private readonly IApplicationDbContext _context;
    private readonly IMachineStateCache _cache;
    private readonly IRealtimeNotificationService _realtime;
    private readonly ICurrentUserService _currentUser;
    private readonly IDowntimeService _downtimeService;
    private readonly IAlertService _alertService;
    private readonly IDateTimeProvider _dateTime;

    public TelemetryService(
        IApplicationDbContext context,
        IMachineStateCache cache,
        IRealtimeNotificationService realtime,
        ICurrentUserService currentUser,
        IDowntimeService downtimeService,
        IAlertService alertService,
        IDateTimeProvider dateTime)
    {
        _context = context;
        _cache = cache;
        _realtime = realtime;
        _currentUser = currentUser;
        _downtimeService = downtimeService;
        _alertService = alertService;
        _dateTime = dateTime;
    }

    public async Task<MachineLiveStateDto> IngestAsync(
        TelemetryIngestRequest request,
        CancellationToken cancellationToken = default)
    {
        var machine = await _context.Machines
            .Include(m => m.ProductionLine)
                .ThenInclude(l => l.Plant)
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Id == request.MachineId, cancellationToken)
            ?? throw new NotFoundException(nameof(Machine), request.MachineId);

        var activeWorkOrder = await _context.WorkOrders
            .FirstOrDefaultAsync(
                w => !w.IsDeleted && w.MachineId == machine.Id && w.Status == WorkOrderStatus.InProgress,
                cancellationToken);

        var oldStatus = machine.Status;
        var nowUtc = _dateTime.UtcNow;
        var timestampUtc = request.TimestampUtc ?? nowUtc;

        machine.Status = request.Status;
        machine.UpdatedAtUtc = nowUtc;

        if (activeWorkOrder is not null && (request.GoodCountDelta > 0 || request.ScrapCountDelta > 0))
        {
            activeWorkOrder.ProducedQuantity += request.GoodCountDelta;
            activeWorkOrder.ScrapQuantity += request.ScrapCountDelta;
            activeWorkOrder.UpdatedAtUtc = nowUtc;
        }

        var telemetry = new MachineTelemetry
        {
            MachineId = machine.Id,
            WorkOrderId = activeWorkOrder?.Id,
            Timestamp = timestampUtc,
            Status = request.Status,
            Speed = request.Speed,
            Temperature = request.Temperature,
            GoodCountDelta = request.GoodCountDelta,
            ScrapCountDelta = request.ScrapCountDelta
        };

        _context.MachineTelemetries.Add(telemetry);
        await _context.SaveChangesAsync(cancellationToken);

        await _downtimeService.ProcessStatusTransitionAsync(
            machine,
            oldStatus,
            request.Status,
            activeWorkOrder?.Id,
            timestampUtc,
            cancellationToken);

        await _alertService.EvaluateTelemetryAsync(
            machine,
            oldStatus,
            request,
            timestampUtc,
            cancellationToken);

        var rollingOee = await CalculateRollingOeeAsync(machine, timestampUtc, cancellationToken);

        var state = BuildLiveStateDto(
            machine,
            activeWorkOrder,
            request.Speed,
            request.Temperature,
            timestampUtc,
            rollingOee);

        _cache.Set(state);

        await _realtime.BroadcastTelemetryAsync(state, cancellationToken);

        if (oldStatus != request.Status)
        {
            await _realtime.BroadcastMachineStatusChangedAsync(
                machine.Id,
                machine.Code,
                machine.ProductionLineId,
                machine.ProductionLine.PlantId,
                oldStatus,
                request.Status,
                timestampUtc,
                cancellationToken);
        }

        return state;
    }

    public async Task<IReadOnlyList<MachineLiveStateDto>> IngestBatchAsync(
        BatchTelemetryIngestRequest request,
        CancellationToken cancellationToken = default)
    {
        var results = new List<MachineLiveStateDto>(request.Items.Count);

        foreach (var item in request.Items)
        {
            var state = await IngestAsync(item, cancellationToken);
            results.Add(state);
        }

        return results;
    }

    public async Task<IReadOnlyList<MachineLiveStateDto>> GetLiveStatesAsync(
        int? plantId = null,
        int? productionLineId = null,
        CancellationToken cancellationToken = default)
    {
        if (!_cache.IsWarm)
        {
            await WarmupLock.WaitAsync(cancellationToken);
            try
            {
                if (!_cache.IsWarm)
                {
                    await WarmCacheAsync(cancellationToken);
                }
            }
            finally
            {
                WarmupLock.Release();
            }
        }

        IEnumerable<MachineLiveStateDto> query = _cache.GetAll();

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue)
        {
            var assignedLineId = _currentUser.AssignedProductionLineId.Value;
            query = query.Where(s => s.ProductionLineId == assignedLineId);
        }

        if (plantId.HasValue)
        {
            query = query.Where(s => s.PlantId == plantId.Value);
        }

        if (productionLineId.HasValue)
        {
            query = query.Where(s => s.ProductionLineId == productionLineId.Value);
        }

        return query
            .OrderBy(s => s.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<TelemetryPointDto>> GetMachineHistoryAsync(
        int machineId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var machine = await _context.Machines
            .AsNoTracking()
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Id == machineId, cancellationToken)
            ?? throw new NotFoundException(nameof(Machine), machineId);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && machine.ProductionLineId != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki makinelerin telemetri geçmişine erişebilir.");
        }

        var clampedLimit = Math.Clamp(limit, 1, 1000);

        var query = _context.MachineTelemetries
            .AsNoTracking()
            .Where(t => t.MachineId == machineId);

        if (fromUtc.HasValue)
        {
            query = query.Where(t => t.Timestamp >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(t => t.Timestamp <= toUtc.Value);
        }

        var points = await query
            .OrderByDescending(t => t.Timestamp)
            .Take(clampedLimit)
            .Select(t => new TelemetryPointDto(
                t.Id,
                t.MachineId,
                t.WorkOrderId,
                t.Timestamp,
                t.Status,
                t.Speed,
                t.Temperature,
                t.GoodCountDelta,
                t.ScrapCountDelta))
            .ToListAsync(cancellationToken);

        points.Reverse();
        return points;
    }

    public async Task<IReadOnlyList<SimulatorMachineInfoDto>> GetSimulatorMachinesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Machines
            .AsNoTracking()
            .Where(m => !m.IsDeleted && m.IsActive)
            .OrderBy(m => m.Code)
            .Select(m => new SimulatorMachineInfoDto(
                m.Id,
                m.Code,
                m.Name,
                m.MachineType,
                m.IdealCycleTimeSeconds,
                m.MaxTemperatureThreshold,
                m.MinSpeedThreshold,
                m.Status))
            .ToListAsync(cancellationToken);
    }

    private async Task WarmCacheAsync(CancellationToken cancellationToken)
    {
        var machines = await _context.Machines
            .AsNoTracking()
            .Include(m => m.ProductionLine)
                .ThenInclude(l => l.Plant)
            .Include(m => m.WorkOrders.Where(w => !w.IsDeleted && w.Status == WorkOrderStatus.InProgress))
            .Include(m => m.Telemetries.OrderByDescending(t => t.Timestamp).Take(1))
            .Where(m => !m.IsDeleted && m.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var machine in machines)
        {
            var latestTelemetry = machine.Telemetries.FirstOrDefault();
            var activeWorkOrder = machine.WorkOrders.FirstOrDefault();

            var state = BuildLiveStateDto(
                machine,
                activeWorkOrder,
                latestTelemetry?.Speed ?? 0m,
                latestTelemetry?.Temperature ?? 0m,
                latestTelemetry?.Timestamp ?? machine.UpdatedAtUtc ?? machine.CreatedAtUtc);

            _cache.Set(state);
        }

        _cache.MarkWarm();
    }

    private async Task<OeeMetricsDto> CalculateRollingOeeAsync(
        Machine machine,
        DateTime asOfUtc,
        CancellationToken cancellationToken)
    {
        var fromUtc = asOfUtc.AddHours(-8);

        var counts = await _context.MachineTelemetries
            .AsNoTracking()
            .Where(t => t.MachineId == machine.Id && t.Timestamp >= fromUtc && t.Timestamp <= asOfUtc)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Good = g.Sum(t => t.GoodCountDelta),
                Scrap = g.Sum(t => t.ScrapCountDelta)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var downtimes = await _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.DowntimeReason)
            .Where(d => !d.IsDeleted
                && d.MachineId == machine.Id
                && d.StartedAtUtc < asOfUtc
                && (d.EndedAtUtc == null || d.EndedAtUtc > fromUtc))
            .ToListAsync(cancellationToken);

        double plannedDowntimeSeconds = 0;
        double unplannedDowntimeSeconds = 0;

        foreach (var dt in downtimes)
        {
            var clampedStart = dt.StartedAtUtc < fromUtc ? fromUtc : dt.StartedAtUtc;
            var rawEnd = dt.EndedAtUtc ?? asOfUtc;
            var clampedEnd = rawEnd > asOfUtc ? asOfUtc : rawEnd;
            var seconds = Math.Max(0.0, (clampedEnd - clampedStart).TotalSeconds);

            if (dt.DowntimeReason?.IsPlanned == true)
            {
                plannedDowntimeSeconds += seconds;
            }
            else
            {
                unplannedDowntimeSeconds += seconds;
            }
        }

        var totalWindowSeconds = (asOfUtc - fromUtc).TotalSeconds;
        var plannedTimeSeconds = Math.Max(0.0, totalWindowSeconds - plannedDowntimeSeconds);
        var actualRunTimeSeconds = Math.Max(0.0, plannedTimeSeconds - unplannedDowntimeSeconds);

        return OeeCalculator.Calculate(
            plannedTimeSeconds,
            actualRunTimeSeconds,
            machine.IdealCycleTimeSeconds,
            counts?.Good ?? 0,
            counts?.Scrap ?? 0,
            unplannedDowntimeSeconds,
            plannedDowntimeSeconds);
    }

    private static MachineLiveStateDto BuildLiveStateDto(
        Machine machine,
        WorkOrder? activeWorkOrder,
        decimal speed,
        decimal temperature,
        DateTime lastUpdatedUtc,
        OeeMetricsDto? rollingOee = null)
    {
        decimal? completionPercentage = activeWorkOrder is null
            ? null
            : activeWorkOrder.TargetQuantity > 0
                ? Math.Round((decimal)activeWorkOrder.ProducedQuantity / activeWorkOrder.TargetQuantity * 100m, 2)
                : 0m;

        return new MachineLiveStateDto(
            machine.Id,
            machine.Code,
            machine.Name,
            machine.MachineType,
            machine.ProductionLineId,
            machine.ProductionLine.Name,
            machine.ProductionLine.PlantId,
            machine.ProductionLine.Plant.Name,
            machine.Status,
            speed,
            temperature,
            machine.IdealCycleTimeSeconds,
            machine.MaxTemperatureThreshold,
            machine.MinSpeedThreshold,
            lastUpdatedUtc,
            activeWorkOrder?.Id,
            activeWorkOrder?.OrderNumber,
            activeWorkOrder?.ProductName,
            activeWorkOrder?.TargetQuantity,
            activeWorkOrder?.ProducedQuantity,
            activeWorkOrder?.ScrapQuantity,
            completionPercentage,
            rollingOee?.OeePercent ?? 0m,
            rollingOee?.AvailabilityPercent ?? 0m,
            rollingOee?.PerformancePercent ?? 0m,
            rollingOee?.QualityPercent ?? 0m);
    }
}
