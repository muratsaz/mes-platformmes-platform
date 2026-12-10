using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.DowntimeReasons;
using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class DowntimeReasonService : IDowntimeReasonService
{
    private readonly IApplicationDbContext _context;

    public DowntimeReasonService(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<DowntimeReasonDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.DowntimeReasons
            .AsNoTracking()
            .Where(r => !r.IsDeleted)
            .OrderBy(r => r.Category)
            .ThenBy(r => r.Code)
            .Select(r => new DowntimeReasonDto(
                r.Id,
                r.Code,
                r.Name,
                r.Category,
                r.IsPlanned,
                r.IsActive,
                r.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<DowntimeReasonDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var reason = await _context.DowntimeReasons
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.Id == id)
            .Select(r => new DowntimeReasonDto(
                r.Id,
                r.Code,
                r.Name,
                r.Category,
                r.IsPlanned,
                r.IsActive,
                r.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return reason ?? throw new NotFoundException(nameof(DowntimeReason), id);
    }

    public async Task<DowntimeReasonDto> CreateAsync(CreateDowntimeReasonRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim();
        var exists = await _context.DowntimeReasons
            .AnyAsync(r => !r.IsDeleted && r.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Downtime reason with code '{code}' already exists.");
        }

        var reason = new DowntimeReason
        {
            Code = code,
            Name = request.Name.Trim(),
            Category = request.Category.Trim(),
            IsPlanned = request.IsPlanned,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.DowntimeReasons.Add(reason);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(reason.Id, cancellationToken);
    }

    public async Task<DowntimeReasonDto> UpdateAsync(int id, UpdateDowntimeReasonRequest request, CancellationToken cancellationToken = default)
    {
        var reason = await _context.DowntimeReasons
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(DowntimeReason), id);

        var code = request.Code.Trim();
        var exists = await _context.DowntimeReasons
            .AnyAsync(r => !r.IsDeleted && r.Id != id && r.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Downtime reason with code '{code}' already exists.");
        }

        reason.Code = code;
        reason.Name = request.Name.Trim();
        reason.Category = request.Category.Trim();
        reason.IsPlanned = request.IsPlanned;
        reason.IsActive = request.IsActive;
        reason.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(reason.Id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var reason = await _context.DowntimeReasons
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(DowntimeReason), id);

        reason.IsDeleted = true;
        reason.IsActive = false;
        reason.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }
}
