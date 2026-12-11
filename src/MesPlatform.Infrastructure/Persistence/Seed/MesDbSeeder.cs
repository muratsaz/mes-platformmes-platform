using MesPlatform.Domain.Entities;
using MesPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MesPlatform.Infrastructure.Persistence.Seed;

public static class MesDbSeeder
{
    public static async Task SeedAsync(
        MesDbContext context,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.UtcNow;

        // 1. Plants
        if (!await context.Plants.AnyAsync(cancellationToken))
        {
            var plants = new List<Plant>
            {
                new()
                {
                    Code = "PLT-TEX",
                    Name = "Kahramanmaraş Tekstil Tesisi",
                    Location = "Kahramanmaraş OSB, Türkiye",
                    Description = "Entegre dokuma ve iplik eğirme üretim tesisi.",
                    IsActive = true
                },
                new()
                {
                    Code = "PLT-PKG",
                    Name = "Kahramanmaraş Ambalaj Üretim Tesisi",
                    Location = "Kahramanmaraş Tomsuklu OSB, Türkiye",
                    Description = "Esnek ambalaj filmi ekstrüzyon ve dilme üretim tesisi.",
                    IsActive = true
                }
            };

            await context.Plants.AddRangeAsync(plants, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} plants.", plants.Count);
        }
        else
        {
            var legacyPlants = (await context.Plants.ToListAsync(cancellationToken))
                .Where(p =>
                    p.Name.Contains("Gaziantep", StringComparison.OrdinalIgnoreCase) ||
                    p.Location.Contains("Gaziantep", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (legacyPlants.Count > 0)
            {
                foreach (var plant in legacyPlants)
                {
                    if (string.Equals(plant.Code, "PLT-TEX", StringComparison.OrdinalIgnoreCase) ||
                        plant.Name.Contains("Tekstil", StringComparison.OrdinalIgnoreCase))
                    {
                        plant.Name = "Kahramanmaraş Tekstil Tesisi";
                        plant.Location = "Kahramanmaraş OSB, Türkiye";
                    }
                    else if (string.Equals(plant.Code, "PLT-PKG", StringComparison.OrdinalIgnoreCase) ||
                             plant.Name.Contains("Ambalaj", StringComparison.OrdinalIgnoreCase))
                    {
                        plant.Name = "Kahramanmaraş Ambalaj Üretim Tesisi";
                        plant.Location = "Kahramanmaraş Tomsuklu OSB, Türkiye";
                    }
                    else
                    {
                        plant.Name = plant.Name.Replace("Gaziantep", "Kahramanmaraş", StringComparison.OrdinalIgnoreCase);
                        plant.Location = plant.Location.Replace("Gaziantep", "Kahramanmaraş", StringComparison.OrdinalIgnoreCase);
                    }
                }

                await context.SaveChangesAsync(cancellationToken);
                logger?.LogInformation("Updated {Count} legacy plant record(s) from Gaziantep to Kahramanmaraş.", legacyPlants.Count);
            }
        }

        var plantsByCode = await context.Plants
            .AsNoTracking()
            .ToDictionaryAsync(p => p.Code, cancellationToken);

        // 2. ProductionLines
        if (!await context.ProductionLines.AnyAsync(cancellationToken))
        {
            var lines = new List<ProductionLine>
            {
                new()
                {
                    PlantId = plantsByCode["PLT-TEX"].Id,
                    Code = "LINE-DOK-A",
                    Name = "Dokuma Hattı A",
                    SectorType = "Tekstil",
                    IsActive = true
                },
                new()
                {
                    PlantId = plantsByCode["PLT-TEX"].Id,
                    Code = "LINE-IPL-B",
                    Name = "İplik Eğirme Hattı B",
                    SectorType = "Tekstil",
                    IsActive = true
                },
                new()
                {
                    PlantId = plantsByCode["PLT-PKG"].Id,
                    Code = "LINE-EKS-1",
                    Name = "Film Ekstrüzyon Hattı 1",
                    SectorType = "Ambalaj",
                    IsActive = true
                }
            };

            await context.ProductionLines.AddRangeAsync(lines, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} production lines.", lines.Count);
        }

        var linesByCode = await context.ProductionLines
            .AsNoTracking()
            .ToDictionaryAsync(l => l.Code, cancellationToken);

        // 3. Machines
        if (!await context.Machines.AnyAsync(cancellationToken))
        {
            var machines = new List<Machine>
            {
                new()
                {
                    ProductionLineId = linesByCode["LINE-DOK-A"].Id,
                    Code = "DOK-01",
                    Name = "Hava Jetli Dokuma Tezgahı 1",
                    MachineType = "Hava Jetli Dokuma",
                    IdealCycleTimeSeconds = 1.80m,
                    MaxTemperatureThreshold = 75.00m,
                    MinSpeedThreshold = 420.00m,
                    MaxDowntimeAlertMinutes = 15,
                    Status = MachineStatus.Running,
                    IsActive = true
                },
                new()
                {
                    ProductionLineId = linesByCode["LINE-DOK-A"].Id,
                    Code = "DOK-02",
                    Name = "Hava Jetli Dokuma Tezgahı 2",
                    MachineType = "Hava Jetli Dokuma",
                    IdealCycleTimeSeconds = 1.80m,
                    MaxTemperatureThreshold = 75.00m,
                    MinSpeedThreshold = 420.00m,
                    MaxDowntimeAlertMinutes = 15,
                    Status = MachineStatus.Running,
                    IsActive = true
                },
                new()
                {
                    ProductionLineId = linesByCode["LINE-DOK-A"].Id,
                    Code = "DOK-03",
                    Name = "Rapierli Dokuma Tezgahı 3",
                    MachineType = "Rapierli Dokuma",
                    IdealCycleTimeSeconds = 2.20m,
                    MaxTemperatureThreshold = 78.00m,
                    MinSpeedThreshold = 350.00m,
                    MaxDowntimeAlertMinutes = 15,
                    Status = MachineStatus.Down,
                    IsActive = true
                },
                new()
                {
                    ProductionLineId = linesByCode["LINE-IPL-B"].Id,
                    Code = "IPL-01",
                    Name = "Ring İplik Makinesi 1",
                    MachineType = "Ring İplik",
                    IdealCycleTimeSeconds = 1.20m,
                    MaxTemperatureThreshold = 70.00m,
                    MinSpeedThreshold = 800.00m,
                    MaxDowntimeAlertMinutes = 15,
                    Status = MachineStatus.Running,
                    IsActive = true
                },
                new()
                {
                    ProductionLineId = linesByCode["LINE-IPL-B"].Id,
                    Code = "IPL-02",
                    Name = "Open-End İplik Makinesi 2",
                    MachineType = "Open-End İplik",
                    IdealCycleTimeSeconds = 1.50m,
                    MaxTemperatureThreshold = 72.00m,
                    MinSpeedThreshold = 650.00m,
                    MaxDowntimeAlertMinutes = 15,
                    Status = MachineStatus.Idle,
                    IsActive = true
                },
                new()
                {
                    ProductionLineId = linesByCode["LINE-EKS-1"].Id,
                    Code = "EKS-01",
                    Name = "Çok Katlı Film Ekstrüderi 1",
                    MachineType = "Film Ekstrüder",
                    IdealCycleTimeSeconds = 3.00m,
                    MaxTemperatureThreshold = 210.00m,
                    MinSpeedThreshold = 120.00m,
                    MaxDowntimeAlertMinutes = 15,
                    Status = MachineStatus.Running,
                    IsActive = true
                },
                new()
                {
                    ProductionLineId = linesByCode["LINE-EKS-1"].Id,
                    Code = "EKS-02",
                    Name = "Çok Katlı Film Ekstrüderi 2",
                    MachineType = "Film Ekstrüder",
                    IdealCycleTimeSeconds = 3.00m,
                    MaxTemperatureThreshold = 210.00m,
                    MinSpeedThreshold = 120.00m,
                    MaxDowntimeAlertMinutes = 15,
                    Status = MachineStatus.Maintenance,
                    IsActive = true
                },
                new()
                {
                    ProductionLineId = linesByCode["LINE-EKS-1"].Id,
                    Code = "KES-01",
                    Name = "Yüksek Hızlı Dilme ve Kesim 1",
                    MachineType = "Dilme ve Kesim",
                    IdealCycleTimeSeconds = 1.00m,
                    MaxTemperatureThreshold = 65.00m,
                    MinSpeedThreshold = 280.00m,
                    MaxDowntimeAlertMinutes = 15,
                    Status = MachineStatus.Running,
                    IsActive = true
                }
            };

            await context.Machines.AddRangeAsync(machines, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} machines.", machines.Count);
        }

        var machinesByCode = await context.Machines
            .AsNoTracking()
            .ToDictionaryAsync(m => m.Code, cancellationToken);

        // 4. Shifts
        if (!await context.Shifts.AnyAsync(cancellationToken))
        {
            var shifts = new List<Shift>
            {
                new()
                {
                    Code = "V1",
                    Name = "Gündüz Vardiyası",
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(16, 0),
                    CrossesMidnight = false,
                    IsActive = true
                },
                new()
                {
                    Code = "V2",
                    Name = "Akşam Vardiyası",
                    StartTime = new TimeOnly(16, 0),
                    EndTime = new TimeOnly(0, 0),
                    CrossesMidnight = true,
                    IsActive = true
                },
                new()
                {
                    Code = "V3",
                    Name = "Gece Vardiyası",
                    StartTime = new TimeOnly(0, 0),
                    EndTime = new TimeOnly(8, 0),
                    CrossesMidnight = false,
                    IsActive = true
                }
            };

            await context.Shifts.AddRangeAsync(shifts, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} shifts.", shifts.Count);
        }

        var shiftsByCode = await context.Shifts
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Code, cancellationToken);

        // 5. DowntimeReasons
        if (!await context.DowntimeReasons.AnyAsync(cancellationToken))
        {
            var reasons = new List<DowntimeReason>
            {
                new()
                {
                    Code = "DT-MECH",
                    Name = "Mekanik Arıza",
                    Category = "Mechanical",
                    IsPlanned = false,
                    IsActive = true
                },
                new()
                {
                    Code = "DT-ELEC",
                    Name = "Elektrik Arızası",
                    Category = "Electrical",
                    IsPlanned = false,
                    IsActive = true
                },
                new()
                {
                    Code = "DT-MAT",
                    Name = "Hammadde/İplik Bekleme",
                    Category = "Material",
                    IsPlanned = false,
                    IsActive = true
                },
                new()
                {
                    Code = "DT-CHG",
                    Name = "Kalıp/Bobin Değişimi",
                    Category = "Changeover",
                    IsPlanned = true,
                    IsActive = true
                },
                new()
                {
                    Code = "DT-PM",
                    Name = "Planlı Bakım",
                    Category = "Planned",
                    IsPlanned = true,
                    IsActive = true
                },
                new()
                {
                    Code = "DT-QC",
                    Name = "Kalite Kontrol Durdurması",
                    Category = "Quality",
                    IsPlanned = false,
                    IsActive = true
                }
            };

            await context.DowntimeReasons.AddRangeAsync(reasons, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} downtime reasons.", reasons.Count);
        }

        var reasonsByCode = await context.DowntimeReasons
            .AsNoTracking()
            .ToDictionaryAsync(r => r.Code, cancellationToken);

        // 6. Roles
        if (!await context.Roles.AnyAsync(cancellationToken))
        {
            var roles = new List<Role>
            {
                new()
                {
                    Name = "Admin",
                    Description = "Tam yetkili sistem yöneticisi."
                },
                new()
                {
                    Name = "ProductionManager",
                    Description = "Üretim planlama, OEE analizi ve alarm yönetimi sorumlusu."
                },
                new()
                {
                    Name = "Operator",
                    Description = "Saha makine operatörü ve duruş nedeni atama kullanıcısı."
                }
            };

            await context.Roles.AddRangeAsync(roles, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} roles.", roles.Count);
        }

        var rolesByName = await context.Roles
            .AsNoTracking()
            .ToDictionaryAsync(r => r.Name, cancellationToken);

        // 7. Users
        if (!await context.Users.AnyAsync(cancellationToken))
        {
            var users = new List<User>
            {
                new()
                {
                    Username = "admin",
                    Email = "admin@mesplatform.local",
                    FullName = "Sistem Yöneticisi",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
                    RoleId = rolesByName["Admin"].Id,
                    IsActive = true
                },
                new()
                {
                    Username = "manager",
                    Email = "manager@mesplatform.local",
                    FullName = "Üretim Müdürü",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Manager123!"),
                    RoleId = rolesByName["ProductionManager"].Id,
                    IsActive = true
                },
                new()
                {
                    Username = "operator",
                    Email = "operator@mesplatform.local",
                    FullName = "Hat Operatörü",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Operator123!"),
                    RoleId = rolesByName["Operator"].Id,
                    AssignedProductionLineId = linesByCode["LINE-DOK-A"].Id,
                    IsActive = true
                }
            };

            await context.Users.AddRangeAsync(users, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} demo users.", users.Count);
        }

        var usersByUsername = await context.Users
            .AsNoTracking()
            .ToDictionaryAsync(u => u.Username, cancellationToken);

        // 8. WorkOrders
        if (!await context.WorkOrders.AnyAsync(cancellationToken))
        {
            var shiftV1Id = shiftsByCode["V1"].Id;
            var shiftV2Id = shiftsByCode["V2"].Id;

            var workOrders = new List<WorkOrder>
            {
                new()
                {
                    OrderNumber = "WO-2026-0001",
                    MachineId = machinesByCode["DOK-01"].Id,
                    ShiftId = shiftV1Id,
                    ProductCode = "KMS-301-PNY",
                    ProductName = "30/1 Penye Pamuk Kumaş",
                    TargetQuantity = 5000,
                    ProducedQuantity = 3120,
                    ScrapQuantity = 48,
                    PlannedStartUtc = utcNow.AddHours(-4),
                    PlannedEndUtc = utcNow.AddHours(4),
                    ActualStartUtc = utcNow.AddHours(-3.8),
                    Status = WorkOrderStatus.InProgress
                },
                new()
                {
                    OrderNumber = "WO-2026-0002",
                    MachineId = machinesByCode["DOK-02"].Id,
                    ShiftId = shiftV1Id,
                    ProductCode = "KMS-401-GAB",
                    ProductName = "40/1 Gabardin Dokuma Kumaş",
                    TargetQuantity = 4500,
                    ProducedQuantity = 2760,
                    ScrapQuantity = 35,
                    PlannedStartUtc = utcNow.AddHours(-4),
                    PlannedEndUtc = utcNow.AddHours(4),
                    ActualStartUtc = utcNow.AddHours(-3.9),
                    Status = WorkOrderStatus.InProgress
                },
                new()
                {
                    OrderNumber = "WO-2026-0003",
                    MachineId = machinesByCode["IPL-01"].Id,
                    ShiftId = shiftV1Id,
                    ProductCode = "IPL-201-RNG",
                    ProductName = "20/1 Ring Pamuk İplik",
                    TargetQuantity = 8000,
                    ProducedQuantity = 5420,
                    ScrapQuantity = 62,
                    PlannedStartUtc = utcNow.AddHours(-5),
                    PlannedEndUtc = utcNow.AddHours(3),
                    ActualStartUtc = utcNow.AddHours(-4.9),
                    Status = WorkOrderStatus.InProgress
                },
                new()
                {
                    OrderNumber = "WO-2026-0004",
                    MachineId = machinesByCode["EKS-01"].Id,
                    ShiftId = shiftV1Id,
                    ProductCode = "AMB-050-BOPP",
                    ProductName = "50 Mikron BOPP Ambalaj Filmi",
                    TargetQuantity = 3200,
                    ProducedQuantity = 1980,
                    ScrapQuantity = 41,
                    PlannedStartUtc = utcNow.AddHours(-3),
                    PlannedEndUtc = utcNow.AddHours(5),
                    ActualStartUtc = utcNow.AddHours(-2.9),
                    Status = WorkOrderStatus.InProgress
                },
                new()
                {
                    OrderNumber = "WO-2026-0005",
                    MachineId = machinesByCode["KES-01"].Id,
                    ShiftId = shiftV1Id,
                    ProductCode = "AMB-030-CPP",
                    ProductName = "30 Mikron Dilimlenmiş CPP Film",
                    TargetQuantity = 6000,
                    ProducedQuantity = 3850,
                    ScrapQuantity = 29,
                    PlannedStartUtc = utcNow.AddHours(-3.5),
                    PlannedEndUtc = utcNow.AddHours(4.5),
                    ActualStartUtc = utcNow.AddHours(-3.4),
                    Status = WorkOrderStatus.InProgress
                },
                new()
                {
                    OrderNumber = "WO-2026-0006",
                    MachineId = machinesByCode["IPL-02"].Id,
                    ShiftId = shiftV2Id,
                    ProductCode = "IPL-201-OE",
                    ProductName = "20/1 Open-End İplik",
                    TargetQuantity = 7500,
                    ProducedQuantity = 0,
                    ScrapQuantity = 0,
                    PlannedStartUtc = utcNow.AddHours(2),
                    PlannedEndUtc = utcNow.AddHours(10),
                    Status = WorkOrderStatus.Planned
                }
            };

            await context.WorkOrders.AddRangeAsync(workOrders, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} work orders.", workOrders.Count);
        }

        var activeWorkOrderByMachineId = await context.WorkOrders
            .AsNoTracking()
            .Where(w => w.Status == WorkOrderStatus.InProgress)
            .ToDictionaryAsync(w => w.MachineId, w => w.Id, cancellationToken);

        // 9. Sample Historical Telemetry (24 records per running/down machine over the past 2 hours)
        if (!await context.MachineTelemetries.AnyAsync(cancellationToken))
        {
            var random = new Random(42);
            var telemetries = new List<MachineTelemetry>();
            var targetMachineCodes = new[] { "DOK-01", "DOK-02", "DOK-03", "IPL-01", "EKS-01", "KES-01" };

            foreach (var code in targetMachineCodes)
            {
                var machine = machinesByCode[code];
                activeWorkOrderByMachineId.TryGetValue(machine.Id, out var workOrderId);
                int? nullableWorkOrderId = workOrderId > 0 ? workOrderId : null;

                for (var i = 24; i >= 1; i--)
                {
                    var timestamp = utcNow.AddMinutes(-i * 5);
                    var isDok03DownWindow = code == "DOK-03" && i <= 5;

                    MachineStatus status;
                    decimal speed;
                    decimal temperature;
                    int goodCountDelta;
                    int scrapCountDelta;

                    if (isDok03DownWindow)
                    {
                        status = MachineStatus.Down;
                        speed = 0m;
                        // Temperature spiked right before/at fault, then gradually cools
                        temperature = Math.Round(machine.MaxTemperatureThreshold + 4.5m - (5 - i) * 1.8m, 2);
                        goodCountDelta = 0;
                        scrapCountDelta = 0;
                    }
                    else
                    {
                        status = MachineStatus.Running;
                        var speedFactor = 1.05m + (decimal)(random.NextDouble() * 0.15);
                        speed = Math.Round(machine.MinSpeedThreshold * speedFactor, 2);

                        var baseTemp = machine.MaxTemperatureThreshold * 0.82m;
                        var tempJitter = (decimal)(random.NextDouble() * 6.0 - 2.0);
                        temperature = Math.Round(baseTemp + tempJitter, 2);

                        goodCountDelta = random.Next(85, 145);
                        scrapCountDelta = random.Next(0, 4);
                    }

                    telemetries.Add(new MachineTelemetry
                    {
                        MachineId = machine.Id,
                        WorkOrderId = nullableWorkOrderId,
                        Timestamp = timestamp,
                        Status = status,
                        Speed = speed,
                        Temperature = temperature,
                        GoodCountDelta = goodCountDelta,
                        ScrapCountDelta = scrapCountDelta
                    });
                }
            }

            await context.MachineTelemetries.AddRangeAsync(telemetries, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} historical telemetry records.", telemetries.Count);
        }

        // 10. DowntimeEvents (1 closed with reason assigned, 1 currently open for DOK-03)
        if (!await context.DowntimeEvents.AnyAsync(cancellationToken))
        {
            var dok01 = machinesByCode["DOK-01"];
            var dok03 = machinesByCode["DOK-03"];
            activeWorkOrderByMachineId.TryGetValue(dok01.Id, out var dok01WoId);

            var downtimeEvents = new List<DowntimeEvent>
            {
                new()
                {
                    MachineId = dok01.Id,
                    WorkOrderId = dok01WoId > 0 ? dok01WoId : null,
                    ShiftId = shiftsByCode["V1"].Id,
                    DowntimeReasonId = reasonsByCode["DT-CHG"].Id,
                    StartedAtUtc = utcNow.AddMinutes(-95),
                    EndedAtUtc = utcNow.AddMinutes(-83),
                    DurationSeconds = 720,
                    Notes = "Çözgü leventi ve atkı bobini değişimi tamamlandı.",
                    AssignedByUserId = usersByUsername["operator"].Id
                },
                new()
                {
                    MachineId = dok03.Id,
                    ShiftId = shiftsByCode["V1"].Id,
                    DowntimeReasonId = null,
                    StartedAtUtc = utcNow.AddMinutes(-25),
                    EndedAtUtc = null,
                    DurationSeconds = null,
                    Notes = "Ana tahrik motoru aşırı akım koruma duruşu — bakım ekibi inceliyor."
                }
            };

            await context.DowntimeEvents.AddRangeAsync(downtimeEvents, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} downtime events.", downtimeEvents.Count);
        }

        // 11. Alerts (1 active critical alert, 1 acknowledged warning)
        if (!await context.Alerts.AnyAsync(cancellationToken))
        {
            var dok03 = machinesByCode["DOK-03"];
            var eks01 = machinesByCode["EKS-01"];

            var alerts = new List<Alert>
            {
                new()
                {
                    MachineId = dok03.Id,
                    AlertType = AlertType.MachineFault,
                    Severity = AlertSeverity.Critical,
                    Status = AlertStatus.Active,
                    Title = "DOK-03 Kritik Makine Arızası ve Sıcaklık Aşımı",
                    Message = "Rapierli Dokuma Tezgahı 3 beklenmedik şekilde durdu. Rulman sıcaklığı 82.50 °C ile 78.00 °C eşiğini aştı.",
                    TriggeredValue = 82.50m,
                    ThresholdValue = dok03.MaxTemperatureThreshold
                },
                new()
                {
                    MachineId = eks01.Id,
                    AlertType = AlertType.HighTemperature,
                    Severity = AlertSeverity.Warning,
                    Status = AlertStatus.Acknowledged,
                    Title = "EKS-01 Ekstrüder Bölge 3 Yüksek Sıcaklık Uyarısı",
                    Message = "Çok Katlı Film Ekstrüderi 1 kafa sıcaklığı 212.40 °C olarak ölçüldü (Eşik: 210.00 °C). Soğutma fanı devreye alındı.",
                    TriggeredValue = 212.40m,
                    ThresholdValue = eks01.MaxTemperatureThreshold,
                    AcknowledgedAtUtc = utcNow.AddMinutes(-18),
                    AcknowledgedByUserId = usersByUsername["manager"].Id
                }
            };

            await context.Alerts.AddRangeAsync(alerts, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Seeded {Count} alerts.", alerts.Count);
        }
    }
}
