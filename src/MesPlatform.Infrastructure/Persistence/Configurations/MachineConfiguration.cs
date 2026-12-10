using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MesPlatform.Infrastructure.Persistence.Configurations;

public class MachineConfiguration : IEntityTypeConfiguration<Machine>
{
    public void Configure(EntityTypeBuilder<Machine> builder)
    {
        builder.ToTable("Machines");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code)
            .IsRequired()
            .HasMaxLength(32);

        builder.HasIndex(x => x.Code)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(x => x.MachineType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.IdealCycleTimeSeconds)
            .HasPrecision(10, 2);

        builder.Property(x => x.MaxTemperatureThreshold)
            .HasPrecision(6, 2);

        builder.Property(x => x.MinSpeedThreshold)
            .HasPrecision(10, 2);

        builder.HasOne(x => x.ProductionLine)
            .WithMany(x => x.Machines)
            .HasForeignKey(x => x.ProductionLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
