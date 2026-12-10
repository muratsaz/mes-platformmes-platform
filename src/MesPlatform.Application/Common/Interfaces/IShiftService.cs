using MesPlatform.Application.DTOs.Shifts;

namespace MesPlatform.Application.Common.Interfaces;

public interface IShiftService
{
    Task<IReadOnlyList<ShiftDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ShiftDto> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<ShiftDto> CreateAsync(CreateShiftRequest request, CancellationToken cancellationToken = default);
    Task<ShiftDto> UpdateAsync(int id, UpdateShiftRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
