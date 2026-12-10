using MesPlatform.Application.DTOs.Plants;

namespace MesPlatform.Application.Common.Interfaces;

public interface IPlantService
{
    Task<IReadOnlyList<PlantDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<PlantDto> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<PlantDto> CreateAsync(CreatePlantRequest request, CancellationToken cancellationToken = default);
    Task<PlantDto> UpdateAsync(int id, UpdatePlantRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
