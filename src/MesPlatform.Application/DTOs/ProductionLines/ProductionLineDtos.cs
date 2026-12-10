namespace MesPlatform.Application.DTOs.ProductionLines;

public record ProductionLineDto(
    int Id,
    int PlantId,
    string PlantName,
    string Code,
    string Name,
    string SectorType,
    bool IsActive,
    int MachineCount,
    DateTime CreatedAtUtc);

public record CreateProductionLineRequest(
    int PlantId,
    string Code,
    string Name,
    string SectorType,
    bool IsActive = true);

public record UpdateProductionLineRequest(
    int PlantId,
    string Code,
    string Name,
    string SectorType,
    bool IsActive);
