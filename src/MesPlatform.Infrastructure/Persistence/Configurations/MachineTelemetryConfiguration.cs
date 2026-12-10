using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MesPlatform.Infrastructure.Persistence.Configurations;

public class MachineTelemetryConfiguration : IEntityTypeConfiguration<MachineTelemetry>
{
    public void Configure(EntityTypeBuilder<MachineTelemetry> builder)
    {
        builder.ToTable("MachineTelemetries");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .UseIdentityColumn();

        builder.Property(x => x.Speed)
            .HasPrecision(10, 2);

        builder.Property(x => x.Temperature)
            .HasPrecision(6, 2);

        builder.HasIndex(x => new { x.MachineId, x.Timestamp })
            .HasDatabaseName("IX_MachineTelemetries_MachineId_Timestamp")
            .IsDescending(false, true);

        builder.HasOne(x => x.Machine)
            .WithMany(x => x.Telemetries)
            .HasForeignKey(x => x.MachineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.WorkOrder)
            .WithMany(x => x.Telemetries)
            .HasForeignKey(x => x.WorkOrderId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
