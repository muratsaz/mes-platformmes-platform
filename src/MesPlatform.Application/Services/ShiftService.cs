using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Shifts;
using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class ShiftService : IShiftService
{
    private readonly IApplicationDbContext _context;

    public ShiftService(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ShiftDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Shifts
            .AsNoTracking()
            .Where(s => !s.IsDeleted)
            .OrderBy(s => s.StartTime)
            .Select(s => new ShiftDto(
                s.Id,
                s.Code,
                s.Name,
                s.StartTime,
                s.EndTime,
                s.CrossesMidnight,
                s.IsActive,
                s.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<ShiftDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var shift = await _context.Shifts
            .AsNoTracking()
            .Where(s => !s.IsDeleted && s.Id == id)
            .Select(s => new ShiftDto(
                s.Id,
                s.Code,
                s.Name,
                s.StartTime,
                s.EndTime,
                s.CrossesMidnight,
                s.IsActive,
                s.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return shift ?? throw new NotFoundException(nameof(Shift), id);
    }

    public async Task<ShiftDto> CreateAsync(CreateShiftRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim();
        var exists = await _context.Shifts
            .AnyAsync(s => !s.IsDeleted && s.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Shift with code '{code}' already exists.");
        }

        var shift = new Shift
        {
            Code = code,
            Name = request.Name.Trim(),
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            CrossesMidnight = request.CrossesMidnight,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.Shifts.Add(shift);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(shift.Id, cancellationToken);
    }

    public async Task<ShiftDto> UpdateAsync(int id, UpdateShiftRequest request, CancellationToken cancellationToken = default)
    {
        var shift = await _context.Shifts
            .FirstOrDefaultAsync(s => !s.IsDeleted && s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Shift), id);

        var code = request.Code.Trim();
        var exists = await _context.Shifts
            .AnyAsync(s => !s.IsDeleted && s.Id != id && s.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Shift with code '{code}' already exists.");
        }

        shift.Code = code;
        shift.Name = request.Name.Trim();
        shift.StartTime = request.StartTime;
        shift.EndTime = request.EndTime;
        shift.CrossesMidnight = request.CrossesMidnight;
        shift.IsActive = request.IsActive;
        shift.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(shift.Id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var shift = await _context.Shifts
            .FirstOrDefaultAsync(s => !s.IsDeleted && s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Shift), id);

        shift.IsDeleted = true;
        shift.IsActive = false;
        shift.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }
}
