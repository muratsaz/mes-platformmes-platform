using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Downtimes;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class DowntimeService : IDowntimeService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;
    private readonly IRealtimeNotificationService _realtime;

    public DowntimeService(
        IApplicationDbContext context,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime,
        IRealtimeNotificationService realtime)
    {
        _context = context;
        _currentUser = currentUser;
        _dateTime = dateTime;
        _realtime = realtime;
    }

    public async Task<DowntimeEvent?> ProcessStatusTransitionAsync(
        Machine machine,
        MachineStatus previousStatus,
        MachineStatus newStatus,
        int? activeWorkOrderId,
        DateTime timestampUtc,
        CancellationToken ct = default)
    {
        if (newStatus == MachineStatus.Down)
        {
            var existingOpen = await _context.DowntimeEvents
                .FirstOrDefaultAsync(
                    d => !d.IsDeleted && d.MachineId == machine.Id && d.EndedAtUtc == null,
                    ct);

            if (existingOpen is not null)
            {
                return existingOpen;
            }

            var currentShiftId = await ResolveShiftIdAsync(timestampUtc, ct);

            var downtimeEvent = new DowntimeEvent
            {
                MachineId = machine.Id,
                WorkOrderId = activeWorkOrderId,
                ShiftId = currentShiftId,
                StartedAtUtc = timestampUtc
            };

            _context.DowntimeEvents.Add(downtimeEvent);
            await _context.SaveChangesAsync(ct);

            await BroadcastDowntimeByIdAsync(downtimeEvent.Id, ct);

            return downtimeEvent;
        }

        var openDowntime = await _context.DowntimeEvents
            .FirstOrDefaultAsync(
                d => !d.IsDeleted && d.MachineId == machine.Id && d.EndedAtUtc == null,
                ct);

        if (openDowntime is null)
        {
            return null;
        }

        openDowntime.EndedAtUtc = timestampUtc;
        openDowntime.DurationSeconds = Math.Max(0, (int)(timestampUtc - openDowntime.StartedAtUtc).TotalSeconds);
        openDowntime.UpdatedAtUtc = _dateTime.UtcNow;

        await _context.SaveChangesAsync(ct);
        await BroadcastDowntimeByIdAsync(openDowntime.Id, ct);

        return openDowntime;
    }

    public async Task<IReadOnlyList<DowntimeEventDto>> GetAllAsync(
        int? machineId = null,
        int? productionLineId = null,
        bool? onlyOpen = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue)
        {
            var assignedLineId = _currentUser.AssignedProductionLineId.Value;

            if (productionLineId.HasValue && productionLineId.Value != assignedLineId)
            {
                throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki duruş kayıtlarına erişebilir.");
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
                    throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki makinelerin duruş kayıtlarına erişebilir.");
                }
            }

            productionLineId = assignedLineId;
        }

        var query = _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.Machine)
            .Include(d => d.WorkOrder)
            .Include(d => d.Shift)
            .Include(d => d.DowntimeReason)
            .Include(d => d.AssignedByUser)
            .Where(d => !d.IsDeleted);

        if (machineId.HasValue)
        {
            query = query.Where(d => d.MachineId == machineId.Value);
        }

        if (productionLineId.HasValue)
        {
            query = query.Where(d => d.Machine.ProductionLineId == productionLineId.Value);
        }

        if (onlyOpen.HasValue)
        {
            query = onlyOpen.Value
                ? query.Where(d => d.EndedAtUtc == null)
                : query.Where(d => d.EndedAtUtc != null);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(d => d.EndedAtUtc == null || d.EndedAtUtc >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(d => d.StartedAtUtc <= toUtc.Value);
        }

        var events = await query
            .OrderByDescending(d => d.StartedAtUtc)
            .ToListAsync(ct);

        var nowUtc = _dateTime.UtcNow;
        return events.Select(d => MapToDto(d, nowUtc)).ToList();
    }

    public async Task<DowntimeEventDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var entity = await _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.Machine)
            .Include(d => d.WorkOrder)
            .Include(d => d.Shift)
            .Include(d => d.DowntimeReason)
            .Include(d => d.AssignedByUser)
            .FirstOrDefaultAsync(d => !d.IsDeleted && d.Id == id, ct)
            ?? throw new NotFoundException(nameof(DowntimeEvent), id);

        EnforceOperatorLineAccess(entity.Machine.ProductionLineId);

        return MapToDto(entity, _dateTime.UtcNow);
    }

    public async Task<DowntimeEventDto> AssignReasonAsync(
        int id,
        AssignDowntimeReasonRequest request,
        CancellationToken ct = default)
    {
        var entity = await _context.DowntimeEvents
            .Include(d => d.Machine)
            .FirstOrDefaultAsync(d => !d.IsDeleted && d.Id == id, ct)
            ?? throw new NotFoundException(nameof(DowntimeEvent), id);

        EnforceOperatorLineAccess(entity.Machine.ProductionLineId);

        var reasonExists = await _context.DowntimeReasons
            .AsNoTracking()
            .AnyAsync(r => !r.IsDeleted && r.Id == request.DowntimeReasonId, ct);

        if (!reasonExists)
        {
            throw new NotFoundException(nameof(DowntimeReason), request.DowntimeReasonId);
        }

        entity.DowntimeReasonId = request.DowntimeReasonId;
        entity.Notes = request.Notes?.Trim();
        entity.AssignedByUserId = _currentUser.UserId;
        entity.UpdatedAtUtc = _dateTime.UtcNow;

        await _context.SaveChangesAsync(ct);

        var updatedDto = await BroadcastDowntimeByIdAsync(id, ct);
        return updatedDto ?? await GetByIdAsync(id, ct);
    }

    private async Task<DowntimeEventDto?> BroadcastDowntimeByIdAsync(int id, CancellationToken ct)
    {
        var entity = await _context.DowntimeEvents
            .AsNoTracking()
            .Include(d => d.Machine)
                .ThenInclude(m => m.ProductionLine)
            .Include(d => d.WorkOrder)
            .Include(d => d.Shift)
            .Include(d => d.DowntimeReason)
            .Include(d => d.AssignedByUser)
            .FirstOrDefaultAsync(d => !d.IsDeleted && d.Id == id, ct);

        if (entity is null)
        {
            return null;
        }

        var dto = MapToDto(entity, _dateTime.UtcNow);
        var plantId = entity.Machine.ProductionLine?.PlantId ?? 0;

        await _realtime.BroadcastDowntimeEventAsync(
            dto,
            dto.MachineId,
            dto.ProductionLineId,
            plantId,
            ct);

        return dto;
    }

    private async Task<int?> ResolveShiftIdAsync(DateTime timestampUtc, CancellationToken ct)
    {
        var shifts = await _context.Shifts
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.IsActive)
            .ToListAsync(ct);

        var currentTime = TimeOnly.FromDateTime(timestampUtc);

        foreach (var shift in shifts)
        {
            var isMatch = shift.CrossesMidnight
                ? currentTime >= shift.StartTime || currentTime < shift.EndTime
                : currentTime >= shift.StartTime && currentTime < shift.EndTime;

            if (isMatch)
            {
                return shift.Id;
            }
        }

        return null;
    }

    private void EnforceOperatorLineAccess(int productionLineId)
    {
        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && productionLineId != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki duruş kayıtlarına erişebilir.");
        }
    }

    private static DowntimeEventDto MapToDto(DowntimeEvent entity, DateTime nowUtc)
    {
        var isOpen = entity.EndedAtUtc is null;
        var durationSeconds = entity.DurationSeconds
            ?? (isOpen
                ? Math.Max(0, (int)(nowUtc - entity.StartedAtUtc).TotalSeconds)
                : Math.Max(0, (int)(entity.EndedAtUtc!.Value - entity.StartedAtUtc).TotalSeconds));

        return new DowntimeEventDto(
            entity.Id,
            entity.MachineId,
            entity.Machine.Code,
            entity.Machine.Name,
            entity.Machine.ProductionLineId,
            entity.WorkOrderId,
            entity.WorkOrder?.OrderNumber,
            entity.ShiftId,
            entity.Shift?.Name,
            entity.DowntimeReasonId,
            entity.DowntimeReason?.Code,
            entity.DowntimeReason?.Name,
            entity.DowntimeReason?.IsPlanned,
            entity.StartedAtUtc,
            entity.EndedAtUtc,
            durationSeconds,
            isOpen,
            entity.Notes,
            entity.AssignedByUserId,
            entity.AssignedByUser?.Username);
    }
}
