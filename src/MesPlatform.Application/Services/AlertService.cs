using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Alerts;
using MesPlatform.Application.DTOs.Telemetry;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class AlertService : IAlertService
{
    private readonly IApplicationDbContext _context;
    private readonly IRealtimeNotificationService _realtime;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public AlertService(
        IApplicationDbContext context,
        IRealtimeNotificationService realtime,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime)
    {
        _context = context;
        _realtime = realtime;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    public async Task<IReadOnlyList<AlertDto>> EvaluateTelemetryAsync(
        Machine machine,
        MachineStatus previousStatus,
        TelemetryIngestRequest request,
        DateTime timestampUtc,
        CancellationToken ct = default)
    {
        var candidates = new List<Alert>();

        // 1. HighTemperature
        if (request.Temperature > machine.MaxTemperatureThreshold)
        {
            var severity = request.Temperature >= machine.MaxTemperatureThreshold * 1.10m
                ? AlertSeverity.Critical
                : AlertSeverity.Warning;

            candidates.Add(new Alert
            {
                MachineId = machine.Id,
                AlertType = AlertType.HighTemperature,
                Severity = severity,
                Status = AlertStatus.Active,
                Title = $"Yüksek Sıcaklık - {machine.Code}",
                Message = $"{machine.Name} sıcaklığı {request.Temperature:F1}°C ile eşik değerini ({machine.MaxTemperatureThreshold:F1}°C) aştı.",
                TriggeredValue = request.Temperature,
                ThresholdValue = machine.MaxTemperatureThreshold,
                CreatedAtUtc = timestampUtc
            });
        }

        // 2. LowSpeed
        if (request.Status == MachineStatus.Running && request.Speed < machine.MinSpeedThreshold)
        {
            candidates.Add(new Alert
            {
                MachineId = machine.Id,
                AlertType = AlertType.LowSpeed,
                Severity = AlertSeverity.Warning,
                Status = AlertStatus.Active,
                Title = $"Düşük Hız - {machine.Code}",
                Message = $"{machine.Name} çalışma hızı {request.Speed:F1} ile minimum eşiğin ({machine.MinSpeedThreshold:F1}) altına düştü.",
                TriggeredValue = request.Speed,
                ThresholdValue = machine.MinSpeedThreshold,
                CreatedAtUtc = timestampUtc
            });
        }

        // 3. MachineFault
        if (previousStatus != MachineStatus.Down && request.Status == MachineStatus.Down)
        {
            candidates.Add(new Alert
            {
                MachineId = machine.Id,
                AlertType = AlertType.MachineFault,
                Severity = AlertSeverity.Critical,
                Status = AlertStatus.Active,
                Title = $"Makine Arızası - {machine.Code}",
                Message = $"{machine.Name} durumu {previousStatus} durumundan Down (Arıza) durumuna geçti.",
                CreatedAtUtc = timestampUtc
            });
        }

        // 4. ExtendedDowntime
        var openDowntime = await _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.DowntimeReason)
            .FirstOrDefaultAsync(
                d => !d.IsDeleted && d.MachineId == machine.Id && d.EndedAtUtc == null,
                ct);

        if (openDowntime is not null
            && (openDowntime.DowntimeReasonId == null || openDowntime.DowntimeReason is not { IsPlanned: true }))
        {
            var elapsedMinutes = (timestampUtc - openDowntime.StartedAtUtc).TotalMinutes;
            if (elapsedMinutes >= machine.MaxDowntimeAlertMinutes)
            {
                var roundedMinutes = Math.Round((decimal)elapsedMinutes, 2);
                candidates.Add(new Alert
                {
                    MachineId = machine.Id,
                    AlertType = AlertType.ExtendedDowntime,
                    Severity = AlertSeverity.Critical,
                    Status = AlertStatus.Active,
                    Title = $"Uzun Süreli Duruş - {machine.Code}",
                    Message = $"{machine.Name} {roundedMinutes:F1} dakikadır duruşta (eşik: {machine.MaxDowntimeAlertMinutes} dk).",
                    TriggeredValue = roundedMinutes,
                    ThresholdValue = machine.MaxDowntimeAlertMinutes,
                    CreatedAtUtc = timestampUtc
                });
            }
        }

        if (candidates.Count == 0)
        {
            return Array.Empty<AlertDto>();
        }

        var existingOpenTypes = await _context.Alerts
            .AsNoTracking()
            .Where(a => !a.IsDeleted
                && a.MachineId == machine.Id
                && (a.Status == AlertStatus.Active || a.Status == AlertStatus.Acknowledged))
            .Select(a => a.AlertType)
            .Distinct()
            .ToListAsync(ct);

        var openTypeSet = existingOpenTypes.ToHashSet();
        var newAlerts = candidates
            .Where(c => !openTypeSet.Contains(c.AlertType))
            .ToList();

        if (newAlerts.Count == 0)
        {
            return Array.Empty<AlertDto>();
        }

        _context.Alerts.AddRange(newAlerts);
        await _context.SaveChangesAsync(ct);

        var productionLine = machine.ProductionLine
            ?? await _context.ProductionLines
                .AsNoTracking()
                .FirstAsync(l => l.Id == machine.ProductionLineId, ct);

        var createdDtos = new List<AlertDto>(newAlerts.Count);
        foreach (var alert in newAlerts)
        {
            var dto = new AlertDto(
                alert.Id,
                machine.Id,
                machine.Code,
                machine.Name,
                machine.ProductionLineId,
                productionLine.Name,
                productionLine.PlantId,
                alert.AlertType,
                alert.Severity,
                alert.Status,
                alert.Title,
                alert.Message,
                alert.TriggeredValue,
                alert.ThresholdValue,
                alert.CreatedAtUtc,
                alert.AcknowledgedAtUtc,
                alert.AcknowledgedByUserId,
                null,
                alert.ResolvedAtUtc,
                alert.ResolvedByUserId,
                null);

            createdDtos.Add(dto);

            await _realtime.BroadcastAlertAsync(
                dto,
                machine.Id,
                machine.ProductionLineId,
                productionLine.PlantId,
                ct);
        }

        return createdDtos;
    }

    public async Task<IReadOnlyList<AlertDto>> EvaluateExtendedDowntimesAsync(CancellationToken ct = default)
    {
        var nowUtc = _dateTime.UtcNow;

        var openUnplannedDowntimes = await _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.Machine)
                .ThenInclude(m => m.ProductionLine)
            .Include(d => d.DowntimeReason)
            .Where(d => !d.IsDeleted
                && d.EndedAtUtc == null
                && !d.Machine.IsDeleted
                && d.Machine.IsActive
                && (d.DowntimeReasonId == null || !d.DowntimeReason!.IsPlanned))
            .ToListAsync(ct);

        var breached = openUnplannedDowntimes
            .Where(dt => (nowUtc - dt.StartedAtUtc).TotalMinutes >= dt.Machine.MaxDowntimeAlertMinutes)
            .GroupBy(dt => dt.MachineId)
            .Select(g => g.OrderBy(dt => dt.StartedAtUtc).First())
            .ToList();

        if (breached.Count == 0)
        {
            return Array.Empty<AlertDto>();
        }

        var machineIds = breached.Select(dt => dt.MachineId).ToList();

        var existingMachineIds = await _context.Alerts
            .AsNoTracking()
            .Where(a => !a.IsDeleted
                && machineIds.Contains(a.MachineId)
                && a.AlertType == AlertType.ExtendedDowntime
                && (a.Status == AlertStatus.Active || a.Status == AlertStatus.Acknowledged))
            .Select(a => a.MachineId)
            .Distinct()
            .ToListAsync(ct);

        var existingSet = existingMachineIds.ToHashSet();
        var pending = new List<(Alert Alert, Machine Machine)>();

        foreach (var dt in breached)
        {
            if (existingSet.Contains(dt.MachineId))
            {
                continue;
            }

            var elapsedMinutes = Math.Round((decimal)(nowUtc - dt.StartedAtUtc).TotalMinutes, 2);
            var alert = new Alert
            {
                MachineId = dt.MachineId,
                AlertType = AlertType.ExtendedDowntime,
                Severity = AlertSeverity.Critical,
                Status = AlertStatus.Active,
                Title = $"Uzun Süreli Duruş - {dt.Machine.Code}",
                Message = $"{dt.Machine.Name} {elapsedMinutes:F1} dakikadır duruşta (eşik: {dt.Machine.MaxDowntimeAlertMinutes} dk).",
                TriggeredValue = elapsedMinutes,
                ThresholdValue = dt.Machine.MaxDowntimeAlertMinutes,
                CreatedAtUtc = nowUtc
            };

            pending.Add((alert, dt.Machine));
        }

        if (pending.Count == 0)
        {
            return Array.Empty<AlertDto>();
        }

        _context.Alerts.AddRange(pending.Select(p => p.Alert));
        await _context.SaveChangesAsync(ct);

        var createdDtos = new List<AlertDto>(pending.Count);
        foreach (var (alert, machine) in pending)
        {
            var dto = new AlertDto(
                alert.Id,
                machine.Id,
                machine.Code,
                machine.Name,
                machine.ProductionLineId,
                machine.ProductionLine.Name,
                machine.ProductionLine.PlantId,
                alert.AlertType,
                alert.Severity,
                alert.Status,
                alert.Title,
                alert.Message,
                alert.TriggeredValue,
                alert.ThresholdValue,
                alert.CreatedAtUtc,
                alert.AcknowledgedAtUtc,
                alert.AcknowledgedByUserId,
                null,
                alert.ResolvedAtUtc,
                alert.ResolvedByUserId,
                null);

            createdDtos.Add(dto);

            await _realtime.BroadcastAlertAsync(
                dto,
                machine.Id,
                machine.ProductionLineId,
                machine.ProductionLine.PlantId,
                ct);
        }

        return createdDtos;
    }

    public async Task<IReadOnlyList<AlertDto>> GetAllAsync(
        int? machineId = null,
        AlertSeverity? severity = null,
        AlertStatus? status = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        int? scopedLineId = null;

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue)
        {
            scopedLineId = _currentUser.AssignedProductionLineId.Value;

            if (machineId.HasValue)
            {
                var machineLineId = await _context.Machines
                    .AsNoTracking()
                    .Where(m => !m.IsDeleted && m.Id == machineId.Value)
                    .Select(m => (int?)m.ProductionLineId)
                    .FirstOrDefaultAsync(ct);

                if (machineLineId.HasValue && machineLineId.Value != scopedLineId.Value)
                {
                    throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki makinelerin alarmlarına erişebilir.");
                }
            }
        }

        var query = _context.Alerts
            .AsNoTracking()
            .Include(a => a.Machine)
                .ThenInclude(m => m.ProductionLine)
            .Include(a => a.AcknowledgedByUser)
            .Include(a => a.ResolvedByUser)
            .Where(a => !a.IsDeleted);

        if (scopedLineId.HasValue)
        {
            query = query.Where(a => a.Machine.ProductionLineId == scopedLineId.Value);
        }

        if (machineId.HasValue)
        {
            query = query.Where(a => a.MachineId == machineId.Value);
        }

        if (severity.HasValue)
        {
            query = query.Where(a => a.Severity == severity.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(a => a.CreatedAtUtc >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(a => a.CreatedAtUtc <= toUtc.Value);
        }

        var alerts = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(ct);

        return alerts.Select(MapToDto).ToList();
    }

    public async Task<AlertDto> AcknowledgeAsync(int id, CancellationToken ct = default)
    {
        var alert = await _context.Alerts
            .Include(a => a.Machine)
                .ThenInclude(m => m.ProductionLine)
            .FirstOrDefaultAsync(a => !a.IsDeleted && a.Id == id, ct)
            ?? throw new NotFoundException(nameof(Alert), id);

        EnforceOperatorLineAccess(alert.Machine.ProductionLineId);

        if (alert.Status == AlertStatus.Resolved)
        {
            throw new BusinessRuleException("Çözülmüş bir alarm onaylanamaz.");
        }

        if (alert.Status == AlertStatus.Acknowledged)
        {
            throw new BusinessRuleException("Alarm zaten onaylanmış.");
        }

        var nowUtc = _dateTime.UtcNow;
        alert.Status = AlertStatus.Acknowledged;
        alert.AcknowledgedAtUtc = nowUtc;
        alert.AcknowledgedByUserId = _currentUser.UserId;
        alert.UpdatedAtUtc = nowUtc;

        await _context.SaveChangesAsync(ct);

        var dto = await GetByIdInternalAsync(id, ct);

        await _realtime.BroadcastAlertUpdatedAsync(
            dto,
            alert.MachineId,
            alert.Machine.ProductionLineId,
            alert.Machine.ProductionLine.PlantId,
            ct);

        return dto;
    }

    public async Task<AlertDto> ResolveAsync(int id, CancellationToken ct = default)
    {
        var alert = await _context.Alerts
            .Include(a => a.Machine)
                .ThenInclude(m => m.ProductionLine)
            .FirstOrDefaultAsync(a => !a.IsDeleted && a.Id == id, ct)
            ?? throw new NotFoundException(nameof(Alert), id);

        EnforceOperatorLineAccess(alert.Machine.ProductionLineId);

        if (alert.Status == AlertStatus.Resolved)
        {
            throw new BusinessRuleException("Alarm zaten çözülmüş.");
        }

        var nowUtc = _dateTime.UtcNow;
        alert.Status = AlertStatus.Resolved;
        alert.ResolvedAtUtc = nowUtc;
        alert.ResolvedByUserId = _currentUser.UserId;
        alert.UpdatedAtUtc = nowUtc;

        await _context.SaveChangesAsync(ct);

        var dto = await GetByIdInternalAsync(id, ct);

        await _realtime.BroadcastAlertUpdatedAsync(
            dto,
            alert.MachineId,
            alert.Machine.ProductionLineId,
            alert.Machine.ProductionLine.PlantId,
            ct);

        return dto;
    }

    private async Task<AlertDto> GetByIdInternalAsync(int id, CancellationToken ct)
    {
        var alert = await _context.Alerts
            .AsNoTracking()
            .Include(a => a.Machine)
                .ThenInclude(m => m.ProductionLine)
            .Include(a => a.AcknowledgedByUser)
            .Include(a => a.ResolvedByUser)
            .FirstAsync(a => a.Id == id, ct);

        return MapToDto(alert);
    }

    private void EnforceOperatorLineAccess(int productionLineId)
    {
        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && productionLineId != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki alarmlara erişebilir.");
        }
    }

    private static AlertDto MapToDto(Alert alert) => new(
        alert.Id,
        alert.MachineId,
        alert.Machine.Code,
        alert.Machine.Name,
        alert.Machine.ProductionLineId,
        alert.Machine.ProductionLine.Name,
        alert.Machine.ProductionLine.PlantId,
        alert.AlertType,
        alert.Severity,
        alert.Status,
        alert.Title,
        alert.Message,
        alert.TriggeredValue,
        alert.ThresholdValue,
        alert.CreatedAtUtc,
        alert.AcknowledgedAtUtc,
        alert.AcknowledgedByUserId,
        alert.AcknowledgedByUser?.Username,
        alert.ResolvedAtUtc,
        alert.ResolvedByUserId,
        alert.ResolvedByUser?.Username);
}
