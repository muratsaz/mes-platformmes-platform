using MesPlatform.Application.DTOs.Machines;

namespace MesPlatform.Application.Common.Interfaces;

public interface IMachineService
{
    Task<IReadOnlyList<MachineDto>> GetAllAsync(int? plantId = null, int? productionLineId = null, CancellationToken cancellationToken = default);
    Task<MachineDto> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<MachineDto> CreateAsync(CreateMachineRequest request, CancellationToken cancellationToken = default);
    Task<MachineDto> UpdateAsync(int id, UpdateMachineRequest request, CancellationToken cancellationToken = default);
    Task<MachineDto> UpdateStatusAsync(int id, UpdateMachineStatusRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
