using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.WorkOrders;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class WorkOrderService : IWorkOrderService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public WorkOrderService(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<WorkOrderDto>> GetAllAsync(
        int? machineId = null,
        WorkOrderStatus? status = null,
        int? shiftId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.WorkOrders
            .AsNoTracking()
            .Include(w => w.Machine)
            .Include(w => w.Shift)
            .Where(w => !w.IsDeleted);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue)
        {
            var lineId = _currentUser.AssignedProductionLineId.Value;
            query = query.Where(w => w.Machine.ProductionLineId == lineId);
        }

        if (machineId.HasValue)
        {
            query = query.Where(w => w.MachineId == machineId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(w => w.Status == status.Value);
        }

        if (shiftId.HasValue)
        {
            query = query.Where(w => w.ShiftId == shiftId.Value);
        }

        var orders = await query
            .OrderByDescending(w => w.PlannedStartUtc)
            .ToListAsync(cancellationToken);

        return orders.Select(MapToDto).ToList();
    }

    public async Task<WorkOrderDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var order = await _context.WorkOrders
            .AsNoTracking()
            .Include(w => w.Machine)
            .Include(w => w.Shift)
            .FirstOrDefaultAsync(w => !w.IsDeleted && w.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkOrder), id);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && order.Machine.ProductionLineId != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki iş emirlerine erişebilir.");
        }

        return MapToDto(order);
    }

    public async Task<WorkOrderDto> CreateAsync(CreateWorkOrderRequest request, CancellationToken cancellationToken = default)
    {
        var machineExists = await _context.Machines
            .AnyAsync(m => !m.IsDeleted && m.Id == request.MachineId, cancellationToken);
        if (!machineExists)
        {
            throw new NotFoundException(nameof(Machine), request.MachineId);
        }

        if (request.ShiftId.HasValue)
        {
            var shiftExists = await _context.Shifts
                .AnyAsync(s => !s.IsDeleted && s.Id == request.ShiftId.Value, cancellationToken);
            if (!shiftExists)
            {
                throw new NotFoundException(nameof(Shift), request.ShiftId.Value);
            }
        }

        var orderNumber = request.OrderNumber.Trim();
        var exists = await _context.WorkOrders
            .AnyAsync(w => !w.IsDeleted && w.OrderNumber.ToLower() == orderNumber.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Work order with number '{orderNumber}' already exists.");
        }

        var order = new WorkOrder
        {
            OrderNumber = orderNumber,
            MachineId = request.MachineId,
            ShiftId = request.ShiftId,
            ProductCode = request.ProductCode.Trim(),
            ProductName = request.ProductName.Trim(),
            TargetQuantity = request.TargetQuantity,
            ProducedQuantity = 0,
            ScrapQuantity = 0,
            PlannedStartUtc = request.PlannedStartUtc,
            PlannedEndUtc = request.PlannedEndUtc,
            Status = WorkOrderStatus.Planned,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.WorkOrders.Add(order);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(order.Id, cancellationToken);
    }

    public async Task<WorkOrderDto> UpdateAsync(int id, UpdateWorkOrderRequest request, CancellationToken cancellationToken = default)
    {
        var order = await _context.WorkOrders
            .FirstOrDefaultAsync(w => !w.IsDeleted && w.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkOrder), id);

        var machineExists = await _context.Machines
            .AnyAsync(m => !m.IsDeleted && m.Id == request.MachineId, cancellationToken);
        if (!machineExists)
        {
            throw new NotFoundException(nameof(Machine), request.MachineId);
        }

        if (request.ShiftId.HasValue)
        {
            var shiftExists = await _context.Shifts
                .AnyAsync(s => !s.IsDeleted && s.Id == request.ShiftId.Value, cancellationToken);
            if (!shiftExists)
            {
                throw new NotFoundException(nameof(Shift), request.ShiftId.Value);
            }
        }

        var orderNumber = request.OrderNumber.Trim();
        var exists = await _context.WorkOrders
            .AnyAsync(w => !w.IsDeleted && w.Id != id && w.OrderNumber.ToLower() == orderNumber.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Work order with number '{orderNumber}' already exists.");
        }

        if (order.Status == WorkOrderStatus.InProgress && order.MachineId != request.MachineId)
        {
            var anotherInProgress = await _context.WorkOrders
                .AnyAsync(w => !w.IsDeleted && w.Id != id && w.MachineId == request.MachineId && w.Status == WorkOrderStatus.InProgress, cancellationToken);
            if (anotherInProgress)
            {
                throw new BusinessRuleException($"Machine with id '{request.MachineId}' already has an active work order in progress.");
            }
        }

        order.OrderNumber = orderNumber;
        order.MachineId = request.MachineId;
        order.ShiftId = request.ShiftId;
        order.ProductCode = request.ProductCode.Trim();
        order.ProductName = request.ProductName.Trim();
        order.TargetQuantity = request.TargetQuantity;
        order.ProducedQuantity = request.ProducedQuantity;
        order.ScrapQuantity = request.ScrapQuantity;
        order.PlannedStartUtc = request.PlannedStartUtc;
        order.PlannedEndUtc = request.PlannedEndUtc;
        order.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(order.Id, cancellationToken);
    }

    public async Task<WorkOrderDto> UpdateStatusAsync(int id, UpdateWorkOrderStatusRequest request, CancellationToken cancellationToken = default)
    {
        var order = await _context.WorkOrders
            .Include(w => w.Machine)
            .FirstOrDefaultAsync(w => !w.IsDeleted && w.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkOrder), id);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && order.Machine.ProductionLineId != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattındaki iş emirlerinin durumunu güncelleyebilir.");
        }

        if (order.Status == request.Status)
        {
            return await GetByIdAsync(order.Id, cancellationToken);
        }

        if (order.Status is WorkOrderStatus.Completed or WorkOrderStatus.Cancelled)
        {
            throw new BusinessRuleException($"Cannot change status of a {order.Status} work order.");
        }

        if (request.Status == WorkOrderStatus.InProgress)
        {
            var hasActiveOrderOnMachine = await _context.WorkOrders
                .AnyAsync(
                    w => !w.IsDeleted && w.Id != id && w.MachineId == order.MachineId && w.Status == WorkOrderStatus.InProgress,
                    cancellationToken);

            if (hasActiveOrderOnMachine)
            {
                throw new BusinessRuleException(
                    $"Machine with id '{order.MachineId}' already has an active work order in progress. Only one InProgress work order per machine is allowed.");
            }

            order.ActualStartUtc ??= DateTime.UtcNow;
        }
        else if (request.Status == WorkOrderStatus.Completed)
        {
            order.ActualStartUtc ??= DateTime.UtcNow;
            order.ActualEndUtc = DateTime.UtcNow;
        }

        order.Status = request.Status;
        order.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(order.Id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var order = await _context.WorkOrders
            .FirstOrDefaultAsync(w => !w.IsDeleted && w.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkOrder), id);

        if (order.Status == WorkOrderStatus.InProgress)
        {
            throw new BusinessRuleException("Cannot delete a work order that is currently InProgress.");
        }

        order.IsDeleted = true;
        order.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static WorkOrderDto MapToDto(WorkOrder order)
    {
        var completionPercentage = order.TargetQuantity > 0
            ? Math.Round((decimal)order.ProducedQuantity / order.TargetQuantity * 100m, 2)
            : 0m;

        return new WorkOrderDto(
            order.Id,
            order.OrderNumber,
            order.MachineId,
            order.Machine.Code,
            order.Machine.Name,
            order.ShiftId,
            order.Shift is { IsDeleted: false } ? order.Shift.Name : null,
            order.ProductCode,
            order.ProductName,
            order.TargetQuantity,
            order.ProducedQuantity,
            order.ScrapQuantity,
            completionPercentage,
            order.PlannedStartUtc,
            order.PlannedEndUtc,
            order.ActualStartUtc,
            order.ActualEndUtc,
            order.Status,
            order.CreatedAtUtc);
    }
}
