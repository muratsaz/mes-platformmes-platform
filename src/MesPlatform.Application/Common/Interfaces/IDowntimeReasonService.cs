using MesPlatform.Application.DTOs.DowntimeReasons;

namespace MesPlatform.Application.Common.Interfaces;

public interface IDowntimeReasonService
{
    Task<IReadOnlyList<DowntimeReasonDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<DowntimeReasonDto> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<DowntimeReasonDto> CreateAsync(CreateDowntimeReasonRequest request, CancellationToken cancellationToken = default);
    Task<DowntimeReasonDto> UpdateAsync(int id, UpdateDowntimeReasonRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
