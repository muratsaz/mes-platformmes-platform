using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Plants;
using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class PlantService : IPlantService
{
    private readonly IApplicationDbContext _context;

    public PlantService(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PlantDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Plants
            .AsNoTracking()
            .Where(p => !p.IsDeleted)
            .OrderBy(p => p.Code)
            .Select(p => new PlantDto(
                p.Id,
                p.Code,
                p.Name,
                p.Location,
                p.Description,
                p.IsActive,
                p.ProductionLines.Count(l => !l.IsDeleted),
                p.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<PlantDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var plant = await _context.Plants
            .AsNoTracking()
            .Where(p => !p.IsDeleted && p.Id == id)
            .Select(p => new PlantDto(
                p.Id,
                p.Code,
                p.Name,
                p.Location,
                p.Description,
                p.IsActive,
                p.ProductionLines.Count(l => !l.IsDeleted),
                p.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return plant ?? throw new NotFoundException(nameof(Plant), id);
    }

    public async Task<PlantDto> CreateAsync(CreatePlantRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim();

        var exists = await _context.Plants
            .AnyAsync(p => !p.IsDeleted && p.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Plant with code '{code}' already exists.");
        }

        var plant = new Plant
        {
            Code = code,
            Name = request.Name.Trim(),
            Location = request.Location.Trim(),
            Description = request.Description?.Trim(),
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.Plants.Add(plant);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(plant.Id, cancellationToken);
    }

    public async Task<PlantDto> UpdateAsync(int id, UpdatePlantRequest request, CancellationToken cancellationToken = default)
    {
        var plant = await _context.Plants
            .FirstOrDefaultAsync(p => !p.IsDeleted && p.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Plant), id);

        var code = request.Code.Trim();

        var exists = await _context.Plants
            .AnyAsync(p => !p.IsDeleted && p.Id != id && p.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Plant with code '{code}' already exists.");
        }

        plant.Code = code;
        plant.Name = request.Name.Trim();
        plant.Location = request.Location.Trim();
        plant.Description = request.Description?.Trim();
        plant.IsActive = request.IsActive;
        plant.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(plant.Id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var plant = await _context.Plants
            .FirstOrDefaultAsync(p => !p.IsDeleted && p.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Plant), id);

        plant.IsDeleted = true;
        plant.IsActive = false;
        plant.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }
}
