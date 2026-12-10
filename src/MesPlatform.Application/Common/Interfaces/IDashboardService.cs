using MesPlatform.Application.DTOs.Dashboard;

namespace MesPlatform.Application.Common.Interfaces;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken ct = default);
}
