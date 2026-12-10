namespace MesPlatform.Application.DTOs.Auth;

public record LoginRequest(
    string Username,
    string Password);

public record RefreshTokenRequest(
    string RefreshToken);

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    UserDto User);

public record UserDto(
    int Id,
    string Username,
    string Email,
    string FullName,
    int RoleId,
    string RoleName,
    int? AssignedProductionLineId,
    string? AssignedProductionLineName,
    bool IsActive,
    DateTime CreatedAtUtc);

public record CreateUserRequest(
    string Username,
    string Email,
    string FullName,
    string Password,
    int RoleId,
    int? AssignedProductionLineId,
    bool IsActive = true);

public record UpdateUserRequest(
    string Email,
    string FullName,
    string? Password,
    int RoleId,
    int? AssignedProductionLineId,
    bool IsActive);

public record RoleDto(
    int Id,
    string Name,
    string? Description);
