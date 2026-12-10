namespace MesPlatform.Application.DTOs.DowntimeReasons;

public record DowntimeReasonDto(
    int Id,
    string Code,
    string Name,
    string Category,
    bool IsPlanned,
    bool IsActive,
    DateTime CreatedAtUtc);

public record CreateDowntimeReasonRequest(
    string Code,
    string Name,
    string Category,
    bool IsPlanned,
    bool IsActive = true);

public record UpdateDowntimeReasonRequest(
    string Code,
    string Name,
    string Category,
    bool IsPlanned,
    bool IsActive);
