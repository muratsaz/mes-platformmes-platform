using System.Security.Cryptography;
using System.Text;
using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.Common.Models;
using MesPlatform.Application.DTOs.Auth;
using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MesPlatform.Application.Services;

public class AuthService : IAuthService
{
    private readonly IApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly JwtSettings _jwtSettings;

    public AuthService(
        IApplicationDbContext context,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IOptions<JwtSettings> jwtOptions)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _jwtSettings = jwtOptions.Value;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var username = request.Username.Trim().ToLower();

        var user = await _context.Users
            .Include(u => u.Role)
            .Include(u => u.AssignedProductionLine)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Username.ToLower() == username, cancellationToken);

        if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedException("Invalid username or password.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("User account is inactive.");
        }

        var accessToken = _jwtTokenService.GenerateAccessToken(user);
        var refreshToken = _jwtTokenService.GenerateRefreshToken();
        var expiresAtUtc = _jwtTokenService.GetAccessTokenExpiryUtc();

        user.RefreshToken = HashRefreshToken(refreshToken);
        user.RefreshTokenExpiryUtc = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            accessToken,
            refreshToken,
            expiresAtUtc,
            MapUserDto(user));
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var hashedToken = HashRefreshToken(request.RefreshToken);

        var user = await _context.Users
            .Include(u => u.Role)
            .Include(u => u.AssignedProductionLine)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.RefreshToken == hashedToken, cancellationToken);

        if (user is null || user.RefreshTokenExpiryUtc is null || user.RefreshTokenExpiryUtc <= DateTime.UtcNow)
        {
            throw new UnauthorizedException("Invalid or expired refresh token.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("User account is inactive.");
        }

        var accessToken = _jwtTokenService.GenerateAccessToken(user);
        var refreshToken = _jwtTokenService.GenerateRefreshToken();
        var expiresAtUtc = _jwtTokenService.GetAccessTokenExpiryUtc();

        user.RefreshToken = HashRefreshToken(refreshToken);
        user.RefreshTokenExpiryUtc = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpirationDays);
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            accessToken,
            refreshToken,
            expiresAtUtc,
            MapUserDto(user));
    }

    public async Task RevokeAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == userId, cancellationToken);

        if (user is null)
        {
            throw new NotFoundException(nameof(User), userId);
        }

        user.RefreshToken = null;
        user.RefreshTokenExpiryUtc = null;
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<UserDto> GetCurrentUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.AssignedProductionLine)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == userId, cancellationToken);

        if (user is null)
        {
            throw new NotFoundException(nameof(User), userId);
        }

        return MapUserDto(user);
    }

    private static string HashRefreshToken(string refreshToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static UserDto MapUserDto(User user) => new(
        user.Id,
        user.Username,
        user.Email,
        user.FullName,
        user.RoleId,
        user.Role.Name,
        user.AssignedProductionLineId,
        user.AssignedProductionLine is { IsDeleted: false } ? user.AssignedProductionLine.Name : null,
        user.IsActive,
        user.CreatedAtUtc);
}
