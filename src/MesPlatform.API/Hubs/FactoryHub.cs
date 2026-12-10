using System.Security.Claims;
using MesPlatform.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.API.Hubs;

[Authorize]
public sealed class FactoryHub : Hub
{
    private const string AssignedLineClaimType = "assignedProductionLineId";

    private readonly IApplicationDbContext _dbContext;
    private readonly IMachineStateCache _cache;

    public FactoryHub(IApplicationDbContext dbContext, IMachineStateCache cache)
    {
        _dbContext = dbContext;
        _cache = cache;
    }

    public override async Task OnConnectedAsync()
    {
        if (TryGetRestrictedOperatorLineId(out var assignedLineId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"line-{assignedLineId}");
        }
        else
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "all-machines");
        }

        await base.OnConnectedAsync();
    }

    public async Task JoinPlantGroup(int plantId)
    {
        if (TryGetRestrictedOperatorLineId(out _))
        {
            throw new HubException("Bu fabrikaya abone olma yetkiniz yok.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"plant-{plantId}");
    }

    public Task LeavePlantGroup(int plantId)
        => Groups.RemoveFromGroupAsync(Context.ConnectionId, $"plant-{plantId}");

    public async Task JoinLineGroup(int productionLineId)
    {
        if (TryGetRestrictedOperatorLineId(out var assignedLineId) && productionLineId != assignedLineId)
        {
            throw new HubException("Bu üretim hattına abone olma yetkiniz yok.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"line-{productionLineId}");
    }

    public Task LeaveLineGroup(int productionLineId)
        => Groups.RemoveFromGroupAsync(Context.ConnectionId, $"line-{productionLineId}");

    public async Task JoinMachineGroup(int machineId)
    {
        if (TryGetRestrictedOperatorLineId(out var assignedLineId))
        {
            int? machineLineId = _cache.Get(machineId)?.ProductionLineId;
            if (!machineLineId.HasValue)
            {
                machineLineId = await _dbContext.Machines
                    .AsNoTracking()
                    .Where(m => !m.IsDeleted && m.Id == machineId)
                    .Select(m => (int?)m.ProductionLineId)
                    .FirstOrDefaultAsync();
            }

            if (!machineLineId.HasValue || machineLineId.Value != assignedLineId)
            {
                throw new HubException("Bu makineye abone olma yetkiniz yok.");
            }
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"machine-{machineId}");
    }

    public Task LeaveMachineGroup(int machineId)
        => Groups.RemoveFromGroupAsync(Context.ConnectionId, $"machine-{machineId}");

    private bool TryGetRestrictedOperatorLineId(out int assignedLineId)
    {
        assignedLineId = 0;

        var role = Context.User?.FindFirstValue(ClaimTypes.Role);
        if (!string.Equals(role, "Operator", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rawLineId = Context.User?.FindFirstValue(AssignedLineClaimType);
        return int.TryParse(rawLineId, out assignedLineId);
    }
}
