using System.Security.Claims;
using MesPlatform.Application.Common.Interfaces;

namespace MesPlatform.API.Services;

public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public int? UserId
    {
        get
        {
            var raw = User?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User?.FindFirstValue("sub");

            return int.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Role => User?.FindFirstValue(ClaimTypes.Role);

    public int? AssignedProductionLineId
    {
        get
        {
            var raw = User?.FindFirstValue("assignedProductionLineId");
            return int.TryParse(raw, out var lineId) ? lineId : null;
        }
    }

    public bool IsOperator => string.Equals(Role, "Operator", StringComparison.OrdinalIgnoreCase);
}
