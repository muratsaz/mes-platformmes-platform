namespace MesPlatform.Application.DTOs.Plants;

public record PlantDto(
    int Id,
    string Code,
    string Name,
    string Location,
    string? Description,
    bool IsActive,
    int LineCount,
    DateTime CreatedAtUtc);

public record CreatePlantRequest(
    string Code,
    string Name,
    string Location,
    string? Description,
    bool IsActive = true);

public record UpdatePlantRequest(
    string Code,
    string Name,
    string Location,
    string? Description,
    bool IsActive);
