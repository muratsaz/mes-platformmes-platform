using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<Plant> Plants { get; }
    DbSet<ProductionLine> ProductionLines { get; }
    DbSet<Machine> Machines { get; }
    DbSet<Shift> Shifts { get; }
    DbSet<WorkOrder> WorkOrders { get; }
    DbSet<MachineTelemetry> MachineTelemetries { get; }
    DbSet<DowntimeReason> DowntimeReasons { get; }
    DbSet<DowntimeEvent> DowntimeEvents { get; }
    DbSet<Alert> Alerts { get; }
    DbSet<Role> Roles { get; }
    DbSet<User> Users { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
