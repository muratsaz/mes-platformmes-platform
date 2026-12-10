using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MesPlatform.Infrastructure.Persistence.Configurations;

public class DowntimeEventConfiguration : IEntityTypeConfiguration<DowntimeEvent>
{
    public void Configure(EntityTypeBuilder<DowntimeEvent> builder)
    {
        builder.ToTable("DowntimeEvents");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Notes)
            .HasMaxLength(1000);

        builder.HasIndex(x => new { x.MachineId, x.EndedAtUtc });

        builder.HasOne(x => x.Machine)
            .WithMany(x => x.DowntimeEvents)
            .HasForeignKey(x => x.MachineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.WorkOrder)
            .WithMany(x => x.DowntimeEvents)
            .HasForeignKey(x => x.WorkOrderId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.Shift)
            .WithMany(x => x.DowntimeEvents)
            .HasForeignKey(x => x.ShiftId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.DowntimeReason)
            .WithMany(x => x.DowntimeEvents)
            .HasForeignKey(x => x.DowntimeReasonId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AssignedByUser)
            .WithMany()
            .HasForeignKey(x => x.AssignedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
