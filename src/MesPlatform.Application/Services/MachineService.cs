using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Machines;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class MachineService : IMachineService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IMachineStateCache _cache;
    private readonly IDowntimeService _downtimeService;
    private readonly IRealtimeNotificationService _realtime;
    private readonly IDateTimeProvider _dateTime;

    public MachineService(
        IApplicationDbContext context,
        ICurrentUserService currentUser,
        IMachineStateCache cache,
        IDowntimeService downtimeService,
        IRealtimeNotificationService realtime,
        IDateTimeProvider dateTime)
    {
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
        _downtimeService = downtimeService;
        _realtime = realtime;
        _dateTime = dateTime;
    }

    public async Task<IReadOnlyList<MachineDto>> GetAllAsync(
        int? plantId = null,
        int? productionLineId = null,
        MachineStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Machines
            .AsNoTracking()
            .Include(m => m.ProductionLine)
                .ThenInclude(l => l.Plant)
            .Include(m => m.WorkOrders.Where(w => !w.IsDeleted && w.Status == WorkOrderStatus.InProgress))
            .Where(m => !m.IsDeleted);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue)
        {
            var lineId = _currentUser.AssignedProductionLineId.Value;
            query = query.Where(m => m.ProductionLineId == lineId);
        }

        if (plantId.HasValue)
        {
            query = query.Where(m => m.ProductionLine.PlantId == plantId.Value);
        }

        if (productionLineId.HasValue)
        {
            query = query.Where(m => m.ProductionLineId == productionLineId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(m => m.Status == status.Value);
        }

        var machines = await query
            .OrderBy(m => m.Code)
            .ToListAsync(cancellationToken);

        return machines.Select(MapToDto).ToList();
    }

    public async Task<MachineDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var machine = await _context.Machines
            .AsNoTracking()
            .Include(m => m.ProductionLine)
                .ThenInclude(l => l.Plant)
            .Include(m => m.WorkOrders.Where(w => !w.IsDeleted && w.Status == WorkOrderStatus.InProgress))
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Machine), id);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && machine.ProductionLineId != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki makinelere erişebilir.");
        }

        return MapToDto(machine);
    }

    public async Task<MachineDto> CreateAsync(CreateMachineRequest request, CancellationToken cancellationToken = default)
    {
        var lineExists = await _context.ProductionLines
            .AnyAsync(l => !l.IsDeleted && l.Id == request.ProductionLineId, cancellationToken);
        if (!lineExists)
        {
            throw new NotFoundException(nameof(ProductionLine), request.ProductionLineId);
        }

        var code = request.Code.Trim();
        var exists = await _context.Machines
            .AnyAsync(m => !m.IsDeleted && m.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Machine with code '{code}' already exists.");
        }

        var machine = new Machine
        {
            ProductionLineId = request.ProductionLineId,
            Code = code,
            Name = request.Name.Trim(),
            MachineType = request.MachineType.Trim(),
            IdealCycleTimeSeconds = request.IdealCycleTimeSeconds,
            MaxTemperatureThreshold = request.MaxTemperatureThreshold,
            MinSpeedThreshold = request.MinSpeedThreshold,
            MaxDowntimeAlertMinutes = request.MaxDowntimeAlertMinutes,
            Status = MachineStatus.Idle,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.Machines.Add(machine);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(machine.Id, cancellationToken);
    }

    public async Task<MachineDto> UpdateAsync(int id, UpdateMachineRequest request, CancellationToken cancellationToken = default)
    {
        var machine = await _context.Machines
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Machine), id);

        var lineExists = await _context.ProductionLines
            .AnyAsync(l => !l.IsDeleted && l.Id == request.ProductionLineId, cancellationToken);
        if (!lineExists)
        {
            throw new NotFoundException(nameof(ProductionLine), request.ProductionLineId);
        }

        var code = request.Code.Trim();
        var exists = await _context.Machines
            .AnyAsync(m => !m.IsDeleted && m.Id != id && m.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Machine with code '{code}' already exists.");
        }

        machine.ProductionLineId = request.ProductionLineId;
        machine.Code = code;
        machine.Name = request.Name.Trim();
        machine.MachineType = request.MachineType.Trim();
        machine.IdealCycleTimeSeconds = request.IdealCycleTimeSeconds;
        machine.MaxTemperatureThreshold = request.MaxTemperatureThreshold;
        machine.MinSpeedThreshold = request.MinSpeedThreshold;
        machine.MaxDowntimeAlertMinutes = request.MaxDowntimeAlertMinutes;
        machine.IsActive = request.IsActive;
        machine.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        var updatedDto = await GetByIdAsync(machine.Id, cancellationToken);

        if (!machine.IsActive)
        {
            _cache.Remove(machine.Id);
        }
        else if (_cache.Get(machine.Id) is { } cached)
        {
            _cache.Set(cached with
            {
                MachineCode = updatedDto.Code,
                MachineName = updatedDto.Name,
                MachineType = updatedDto.MachineType,
                ProductionLineId = updatedDto.ProductionLineId,
                ProductionLineName = updatedDto.ProductionLineName,
                PlantId = updatedDto.PlantId,
                PlantName = updatedDto.PlantName,
                IdealCycleTimeSeconds = updatedDto.IdealCycleTimeSeconds,
                MaxTemperatureThreshold = updatedDto.MaxTemperatureThreshold,
                MinSpeedThreshold = updatedDto.MinSpeedThreshold,
                Status = updatedDto.Status
            });
        }

        return updatedDto;
    }

    public async Task<MachineDto> UpdateStatusAsync(int id, UpdateMachineStatusRequest request, CancellationToken cancellationToken = default)
    {
        var machine = await _context.Machines
            .Include(m => m.ProductionLine)
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Machine), id);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && machine.ProductionLineId != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki makinelerin durumunu güncelleyebilir.");
        }

        var oldStatus = machine.Status;
        var nowUtc = _dateTime.UtcNow;

        machine.Status = request.Status;
        machine.UpdatedAtUtc = nowUtc;

        await _context.SaveChangesAsync(cancellationToken);

        if (_cache.Get(machine.Id) is { } cached)
        {
            _cache.Set(cached with
            {
                Status = machine.Status,
                LastUpdatedUtc = nowUtc
            });
        }

        if (oldStatus != request.Status)
        {
            var activeWorkOrderId = await _context.WorkOrders
                .AsNoTracking()
                .Where(w => !w.IsDeleted && w.MachineId == machine.Id && w.Status == WorkOrderStatus.InProgress)
                .Select(w => (int?)w.Id)
                .FirstOrDefaultAsync(cancellationToken);

            await _downtimeService.ProcessStatusTransitionAsync(
                machine,
                oldStatus,
                request.Status,
                activeWorkOrderId,
                nowUtc,
                cancellationToken);

            await _realtime.BroadcastMachineStatusChangedAsync(
                machine.Id,
                machine.Code,
                machine.ProductionLineId,
                machine.ProductionLine.PlantId,
                oldStatus,
                request.Status,
                nowUtc,
                cancellationToken);
        }

        return await GetByIdAsync(machine.Id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var machine = await _context.Machines
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Machine), id);

        var hasActiveWorkOrder = await _context.WorkOrders
            .AnyAsync(w => !w.IsDeleted && w.MachineId == id && w.Status == WorkOrderStatus.InProgress, cancellationToken);
        if (hasActiveWorkOrder)
        {
            throw new BusinessRuleException("Aktif (InProgress) iş emri bulunan makine silinemez.");
        }

        machine.IsDeleted = true;
        machine.IsActive = false;
        machine.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        _cache.Remove(id);
    }

    private static MachineDto MapToDto(Machine machine)
    {
        var activeOrder = machine.WorkOrders.FirstOrDefault();
        ActiveWorkOrderSummaryDto? activeOrderSummary = activeOrder is null
            ? null
            : new ActiveWorkOrderSummaryDto(
                activeOrder.Id,
                activeOrder.OrderNumber,
                activeOrder.ProductCode,
                activeOrder.ProductName,
                activeOrder.TargetQuantity,
                activeOrder.ProducedQuantity,
                activeOrder.ScrapQuantity,
                activeOrder.TargetQuantity > 0
                    ? Math.Round((decimal)activeOrder.ProducedQuantity / activeOrder.TargetQuantity * 100m, 2)
                    : 0m);

        return new MachineDto(
            machine.Id,
            machine.ProductionLineId,
            machine.ProductionLine.Name,
            machine.ProductionLine.PlantId,
            machine.ProductionLine.Plant.Name,
            machine.Code,
            machine.Name,
            machine.MachineType,
            machine.IdealCycleTimeSeconds,
            machine.MaxTemperatureThreshold,
            machine.MinSpeedThreshold,
            machine.MaxDowntimeAlertMinutes,
            machine.Status,
            machine.IsActive,
            activeOrderSummary,
            machine.CreatedAtUtc);
    }
}
