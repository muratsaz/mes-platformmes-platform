using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MesPlatform.Infrastructure.Persistence.Configurations;

public class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    public void Configure(EntityTypeBuilder<WorkOrder> builder)
    {
        builder.ToTable("WorkOrders");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrderNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.HasIndex(x => x.OrderNumber)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        builder.Property(x => x.ProductCode)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.ProductName)
            .IsRequired()
            .HasMaxLength(200);

        builder.HasIndex(x => new { x.MachineId, x.Status });

        builder.HasIndex(w => w.MachineId)
            .HasDatabaseName("UX_WorkOrders_MachineId_InProgress")
            .IsUnique()
            .HasFilter($"[Status] = {(int)WorkOrderStatus.InProgress} AND [IsDeleted] = 0");

        builder.HasOne(x => x.Machine)
            .WithMany(x => x.WorkOrders)
            .HasForeignKey(x => x.MachineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Shift)
            .WithMany(x => x.WorkOrders)
            .HasForeignKey(x => x.ShiftId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
