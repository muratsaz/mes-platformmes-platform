using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using MesPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.UnitTests.Helpers;

public sealed class FakeCurrentUserService : ICurrentUserService
{
    public int? UserId { get; set; }
    public string? Role { get; set; }
    public int? AssignedProductionLineId { get; set; }
    public bool IsOperator { get; set; }

    public static FakeCurrentUserService Admin(int userId = 1) => new()
    {
        UserId = userId,
        Role = "Admin",
        AssignedProductionLineId = null,
        IsOperator = false
    };

    public static FakeCurrentUserService Operator(int userId, int assignedProductionLineId) => new()
    {
        UserId = userId,
        Role = "Operator",
        AssignedProductionLineId = assignedProductionLineId,
        IsOperator = true
    };
}

public sealed class FakeDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow { get; set; } = new(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc);
}

public sealed record SeededTestData(
    Plant Plant,
    ProductionLine Line1,
    Machine Machine1,
    ProductionLine? Line2,
    Machine? Machine2,
    Shift ShiftV1,
    Shift ShiftV2,
    Shift ShiftV3,
    DowntimeReason PlannedReason,
    DowntimeReason UnplannedReason,
    User OperatorUser,
    User AdminUser);

public static class TestHelpers
{
    public static MesDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<MesDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new MesDbContext(options);
    }

    public static async Task<SeededTestData> SeedBasicFactoryAsync(
        MesDbContext context,
        bool includeSecondLine = true)
    {
        var plant = new Plant
        {
            Code = "PLT-TEST",
            Name = "Test Plant",
            Location = "Istanbul",
            IsActive = true
        };
        context.Plants.Add(plant);
        await context.SaveChangesAsync();

        var line1 = new ProductionLine
        {
            PlantId = plant.Id,
            Code = "LINE-1",
            Name = "Production Line 1",
            SectorType = "Automotive",
            IsActive = true
        };
        context.ProductionLines.Add(line1);

        ProductionLine? line2 = null;
        if (includeSecondLine)
        {
            line2 = new ProductionLine
            {
                PlantId = plant.Id,
                Code = "LINE-2",
                Name = "Production Line 2",
                SectorType = "Electronics",
                IsActive = true
            };
            context.ProductionLines.Add(line2);
        }

        await context.SaveChangesAsync();

        var machine1 = new Machine
        {
            ProductionLineId = line1.Id,
            Code = "CNC-01",
            Name = "CNC Mill 01",
            MachineType = "CNC",
            IdealCycleTimeSeconds = 10m,
            MaxTemperatureThreshold = 80m,
            MinSpeedThreshold = 50m,
            MaxDowntimeAlertMinutes = 15,
            Status = MachineStatus.Running,
            IsActive = true
        };
        context.Machines.Add(machine1);

        Machine? machine2 = null;
        if (line2 is not null)
        {
            machine2 = new Machine
            {
                ProductionLineId = line2.Id,
                Code = "SMT-01",
                Name = "SMT Pick & Place 01",
                MachineType = "SMT",
                IdealCycleTimeSeconds = 5m,
                MaxTemperatureThreshold = 70m,
                MinSpeedThreshold = 100m,
                MaxDowntimeAlertMinutes = 10,
                Status = MachineStatus.Running,
                IsActive = true
            };
            context.Machines.Add(machine2);
        }

        var shiftV1 = new Shift
        {
            Code = "V1",
            Name = "Vardiya 1 (Gündüz)",
            StartTime = new TimeOnly(8, 0),
            EndTime = new TimeOnly(16, 0),
            CrossesMidnight = false,
            IsActive = true
        };

        var shiftV2 = new Shift
        {
            Code = "V2",
            Name = "Vardiya 2 (Akşam)",
            StartTime = new TimeOnly(16, 0),
            EndTime = new TimeOnly(0, 0),
            CrossesMidnight = true,
            IsActive = true
        };

        var shiftV3 = new Shift
        {
            Code = "V3",
            Name = "Vardiya 3 (Gece)",
            StartTime = new TimeOnly(0, 0),
            EndTime = new TimeOnly(8, 0),
            CrossesMidnight = false,
            IsActive = true
        };
        context.Shifts.AddRange(shiftV1, shiftV2, shiftV3);

        var plannedReason = new DowntimeReason
        {
            Code = "PLN-MAINT",
            Name = "Planned Maintenance",
            Category = "Maintenance",
            IsPlanned = true,
            IsActive = true
        };

        var unplannedReason = new DowntimeReason
        {
            Code = "UNP-MECH",
            Name = "Mechanical Failure",
            Category = "Breakdown",
            IsPlanned = false,
            IsActive = true
        };
        context.DowntimeReasons.AddRange(plannedReason, unplannedReason);

        var adminRole = new Role { Name = "Admin", Description = "Administrator" };
        var operatorRole = new Role { Name = "Operator", Description = "Line Operator" };
        context.Roles.AddRange(adminRole, operatorRole);
        await context.SaveChangesAsync();

        var adminUser = new User
        {
            Username = "admin.test",
            Email = "admin@test.local",
            FullName = "Test Admin",
            PasswordHash = "hash",
            RoleId = adminRole.Id,
            IsActive = true
        };

        var operatorUser = new User
        {
            Username = "operator.line1",
            Email = "operator1@test.local",
            FullName = "Line 1 Operator",
            PasswordHash = "hash",
            RoleId = operatorRole.Id,
            AssignedProductionLineId = line1.Id,
            IsActive = true
        };
        context.Users.AddRange(adminUser, operatorUser);
        await context.SaveChangesAsync();

        return new SeededTestData(
            plant,
            line1,
            machine1,
            line2,
            machine2,
            shiftV1,
            shiftV2,
            shiftV3,
            plannedReason,
            unplannedReason,
            operatorUser,
            adminUser);
    }
}
