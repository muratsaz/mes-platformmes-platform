using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Auth;
using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class UserService : IUserService
{
    private readonly IApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;

    public UserService(IApplicationDbContext context, IPasswordHasher passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    public async Task<IReadOnlyList<UserDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDeleted)
            .OrderBy(u => u.Username)
            .Select(u => new UserDto(
                u.Id,
                u.Username,
                u.Email,
                u.FullName,
                u.RoleId,
                u.Role.Name,
                u.AssignedProductionLineId,
                u.AssignedProductionLine != null && !u.AssignedProductionLine.IsDeleted
                    ? u.AssignedProductionLine.Name
                    : null,
                u.IsActive,
                u.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<UserDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDeleted && u.Id == id)
            .Select(u => new UserDto(
                u.Id,
                u.Username,
                u.Email,
                u.FullName,
                u.RoleId,
                u.Role.Name,
                u.AssignedProductionLineId,
                u.AssignedProductionLine != null && !u.AssignedProductionLine.IsDeleted
                    ? u.AssignedProductionLine.Name
                    : null,
                u.IsActive,
                u.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return user ?? throw new NotFoundException(nameof(User), id);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        var username = request.Username.Trim();
        var email = request.Email.Trim();

        var usernameExists = await _context.Users
            .AnyAsync(u => !u.IsDeleted && u.Username.ToLower() == username.ToLower(), cancellationToken);
        if (usernameExists)
        {
            throw new ConflictException($"Username '{username}' is already taken.");
        }

        var emailExists = await _context.Users
            .AnyAsync(u => !u.IsDeleted && u.Email.ToLower() == email.ToLower(), cancellationToken);
        if (emailExists)
        {
            throw new ConflictException($"Email '{email}' is already registered.");
        }

        var roleExists = await _context.Roles
            .AnyAsync(r => !r.IsDeleted && r.Id == request.RoleId, cancellationToken);
        if (!roleExists)
        {
            throw new NotFoundException(nameof(Role), request.RoleId);
        }

        if (request.AssignedProductionLineId.HasValue)
        {
            var lineExists = await _context.ProductionLines
                .AnyAsync(l => !l.IsDeleted && l.Id == request.AssignedProductionLineId.Value, cancellationToken);
            if (!lineExists)
            {
                throw new NotFoundException(nameof(ProductionLine), request.AssignedProductionLineId.Value);
            }
        }

        var user = new User
        {
            Username = username,
            Email = email,
            FullName = request.FullName.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            RoleId = request.RoleId,
            AssignedProductionLineId = request.AssignedProductionLineId,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(user.Id, cancellationToken);
    }

    public async Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(User), id);

        var email = request.Email.Trim();

        var emailExists = await _context.Users
            .AnyAsync(u => !u.IsDeleted && u.Id != id && u.Email.ToLower() == email.ToLower(), cancellationToken);
        if (emailExists)
        {
            throw new ConflictException($"Email '{email}' is already registered.");
        }

        var roleExists = await _context.Roles
            .AnyAsync(r => !r.IsDeleted && r.Id == request.RoleId, cancellationToken);
        if (!roleExists)
        {
            throw new NotFoundException(nameof(Role), request.RoleId);
        }

        if (request.AssignedProductionLineId.HasValue)
        {
            var lineExists = await _context.ProductionLines
                .AnyAsync(l => !l.IsDeleted && l.Id == request.AssignedProductionLineId.Value, cancellationToken);
            if (!lineExists)
            {
                throw new NotFoundException(nameof(ProductionLine), request.AssignedProductionLineId.Value);
            }
        }

        user.Email = email;
        user.FullName = request.FullName.Trim();
        user.RoleId = request.RoleId;
        user.AssignedProductionLineId = request.AssignedProductionLineId;
        user.IsActive = request.IsActive;
        user.UpdatedAtUtc = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = _passwordHasher.Hash(request.Password);
        }

        if (!request.IsActive || !string.IsNullOrWhiteSpace(request.Password))
        {
            user.RefreshToken = null;
            user.RefreshTokenExpiryUtc = null;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(user.Id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(User), id);

        user.IsDeleted = true;
        user.IsActive = false;
        user.RefreshToken = null;
        user.RefreshTokenExpiryUtc = null;
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Roles
            .AsNoTracking()
            .Where(r => !r.IsDeleted)
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(r.Id, r.Name, r.Description))
            .ToListAsync(cancellationToken);
    }
}
