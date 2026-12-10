using MesPlatform.Application.DTOs.WorkOrders;
using MesPlatform.Domain.Enums;

namespace MesPlatform.Application.Common.Interfaces;

public interface IWorkOrderService
{
    Task<IReadOnlyList<WorkOrderDto>> GetAllAsync(
        int? machineId = null,
        WorkOrderStatus? status = null,
        int? shiftId = null,
        CancellationToken cancellationToken = default);
    Task<WorkOrderDto> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<WorkOrderDto> CreateAsync(CreateWorkOrderRequest request, CancellationToken cancellationToken = default);
    Task<WorkOrderDto> UpdateAsync(int id, UpdateWorkOrderRequest request, CancellationToken cancellationToken = default);
    Task<WorkOrderDto> UpdateStatusAsync(int id, UpdateWorkOrderStatusRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
