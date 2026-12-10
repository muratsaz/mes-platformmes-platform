using MesPlatform.Application.DTOs.ProductionLines;

namespace MesPlatform.Application.Common.Interfaces;

public interface IProductionLineService
{
    Task<IReadOnlyList<ProductionLineDto>> GetAllAsync(int? plantId = null, CancellationToken cancellationToken = default);
    Task<ProductionLineDto> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<ProductionLineDto> CreateAsync(CreateProductionLineRequest request, CancellationToken cancellationToken = default);
    Task<ProductionLineDto> UpdateAsync(int id, UpdateProductionLineRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
