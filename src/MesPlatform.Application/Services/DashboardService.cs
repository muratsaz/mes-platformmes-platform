using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Dashboard;
using MesPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using DomainOeeCalculator = MesPlatform.Domain.Services.OeeCalculator;

namespace MesPlatform.Application.Services;

public sealed class DashboardService : IDashboardService
{
    private const int OeeWindowHours = 8;
    private const int ParetoWindowHours = 24;
    private const int TopParetoCount = 5;
    private const string UnassignedReasonLabel = "Nedeni Belirtilmemiş";

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public DashboardService(
        IApplicationDbContext context,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime)
    {
        _context = context;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken ct = default)
    {
        var nowUtc = _dateTime.UtcNow;
        int? scopedLineId = _currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            ? _currentUser.AssignedProductionLineId.Value
            : null;

        var machinesQuery = _context.Machines
            .AsNoTracking()
            .Where(m => !m.IsDeleted && m.IsActive);

        if (scopedLineId.HasValue)
        {
            machinesQuery = machinesQuery.Where(m => m.ProductionLineId == scopedLineId.Value);
        }

        var machines = await machinesQuery.ToListAsync(ct);
        var machineIds = machines.Select(m => m.Id).ToList();

        var machineCounts = new MachineStatusCountsDto(
            Running: machines.Count(m => m.Status == MachineStatus.Running),
            Idle: machines.Count(m => m.Status == MachineStatus.Idle),
            Down: machines.Count(m => m.Status == MachineStatus.Down),
            Maintenance: machines.Count(m => m.Status == MachineStatus.Maintenance),
            Total: machines.Count);

        if (machineIds.Count == 0)
        {
            return new DashboardSummaryDto(
                machineCounts,
                ActiveAlertsCount: 0,
                CriticalAlertsCount: 0,
                OpenDowntimesCount: 0,
                AverageOeePercent: 0m,
                AverageAvailabilityPercent: 0m,
                AveragePerformancePercent: 0m,
                AverageQualityPercent: 0m,
                TopDowntimeReasons: Array.Empty<DowntimeParetoItemDto>(),
                GeneratedAtUtc: nowUtc);
        }

        var openAlerts = await _context.Alerts
            .AsNoTracking()
            .Where(a => !a.IsDeleted
                && machineIds.Contains(a.MachineId)
                && (a.Status == AlertStatus.Active || a.Status == AlertStatus.Acknowledged))
            .Select(a => a.Severity)
            .ToListAsync(ct);

        var activeAlertsCount = openAlerts.Count;
        var criticalAlertsCount = openAlerts.Count(s => s == AlertSeverity.Critical);

        var openDowntimesCount = await _context.DowntimeEvents
            .AsNoTracking()
            .CountAsync(
                d => !d.IsDeleted && machineIds.Contains(d.MachineId) && d.EndedAtUtc == null,
                ct);

        // Batch OEE calculation over the last 8 hours across visible active machines
        var oeeFromUtc = nowUtc.AddHours(-OeeWindowHours);
        var totalWindowSeconds = (nowUtc - oeeFromUtc).TotalSeconds;

        var telemetryCounts = await _context.MachineTelemetries
            .AsNoTracking()
            .Where(t => machineIds.Contains(t.MachineId) && t.Timestamp >= oeeFromUtc && t.Timestamp <= nowUtc)
            .GroupBy(t => t.MachineId)
            .Select(g => new
            {
                MachineId = g.Key,
                Good = g.Sum(t => t.GoodCountDelta),
                Scrap = g.Sum(t => t.ScrapCountDelta)
            })
            .ToDictionaryAsync(x => x.MachineId, ct);

        // Fetch 24h downtimes once and reuse for both 8h OEE and 24h Pareto
        var paretoFromUtc = nowUtc.AddHours(-ParetoWindowHours);
        var recentDowntimes = await _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.DowntimeReason)
            .Where(d => !d.IsDeleted
                && machineIds.Contains(d.MachineId)
                && d.StartedAtUtc < nowUtc
                && (d.EndedAtUtc == null || d.EndedAtUtc > paretoFromUtc))
            .ToListAsync(ct);

        var downtimesByMachine = recentDowntimes
            .Where(d => d.EndedAtUtc == null || d.EndedAtUtc > oeeFromUtc)
            .GroupBy(d => d.MachineId)
            .ToDictionary(g => g.Key, g => g.ToList());

        decimal sumOee = 0m;
        decimal sumAvailability = 0m;
        decimal sumPerformance = 0m;
        decimal sumQuality = 0m;

        foreach (var machine in machines)
        {
            var good = telemetryCounts.TryGetValue(machine.Id, out var tc) ? tc.Good : 0;
            var scrap = tc is not null ? tc.Scrap : 0;

            double plannedDowntime = 0;
            double unplannedDowntime = 0;

            if (downtimesByMachine.TryGetValue(machine.Id, out var machineDowntimes))
            {
                foreach (var dt in machineDowntimes)
                {
                    var clampedStart = dt.StartedAtUtc < oeeFromUtc ? oeeFromUtc : dt.StartedAtUtc;
                    var rawEnd = dt.EndedAtUtc ?? nowUtc;
                    var clampedEnd = rawEnd > nowUtc ? nowUtc : rawEnd;
                    var seconds = Math.Max(0.0, (clampedEnd - clampedStart).TotalSeconds);

                    if (dt.DowntimeReason?.IsPlanned == true)
                    {
                        plannedDowntime += seconds;
                    }
                    else
                    {
                        unplannedDowntime += seconds;
                    }
                }
            }

            var result = DomainOeeCalculator.Calculate(
                totalWindowSeconds,
                plannedDowntime,
                unplannedDowntime,
                machine.IdealCycleTimeSeconds,
                good,
                scrap);

            sumAvailability += result.AvailabilityPercent;
            sumPerformance += result.PerformancePercent;
            sumQuality += result.QualityPercent;
            sumOee += result.OeePercent;
        }

        var machineCount = machines.Count;
        var avgOee = Math.Round(sumOee / machineCount, 2);
        var avgAvailability = Math.Round(sumAvailability / machineCount, 2);
        var avgPerformance = Math.Round(sumPerformance / machineCount, 2);
        var avgQuality = Math.Round(sumQuality / machineCount, 2);

        // Top 5 downtime reasons (Pareto, last 24h)
        var paretoGroups = recentDowntimes
            .Select(dt =>
            {
                var clampedStart = dt.StartedAtUtc < paretoFromUtc ? paretoFromUtc : dt.StartedAtUtc;
                var rawEnd = dt.EndedAtUtc ?? nowUtc;
                var clampedEnd = rawEnd > nowUtc ? nowUtc : rawEnd;
                var seconds = Math.Max(0, (int)Math.Round((clampedEnd - clampedStart).TotalSeconds));
                var reasonName = dt.DowntimeReason?.Name ?? UnassignedReasonLabel;
                return new { ReasonName = reasonName, DurationSeconds = seconds };
            })
            .GroupBy(x => x.ReasonName)
            .Select(g => new
            {
                ReasonName = g.Key,
                EventCount = g.Count(),
                TotalDurationSeconds = g.Sum(x => x.DurationSeconds)
            })
            .OrderByDescending(g => g.TotalDurationSeconds)
            .ThenByDescending(g => g.EventCount)
            .ToList();

        var totalParetoDuration = paretoGroups.Sum(g => (long)g.TotalDurationSeconds);

        var topDowntimeReasons = paretoGroups
            .Take(TopParetoCount)
            .Select(g => new DowntimeParetoItemDto(
                g.ReasonName,
                g.EventCount,
                g.TotalDurationSeconds,
                totalParetoDuration > 0
                    ? Math.Round((decimal)g.TotalDurationSeconds / totalParetoDuration * 100m, 2)
                    : 0m))
            .ToList();

        return new DashboardSummaryDto(
            machineCounts,
            activeAlertsCount,
            criticalAlertsCount,
            openDowntimesCount,
            avgOee,
            avgAvailability,
            avgPerformance,
            avgQuality,
            topDowntimeReasons,
            nowUtc);
    }
}
