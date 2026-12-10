using MesPlatform.Application.Common.Exceptions;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.ProductionLines;
using MesPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MesPlatform.Application.Services;

public class ProductionLineService : IProductionLineService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public ProductionLineService(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<ProductionLineDto>> GetAllAsync(int? plantId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ProductionLines
            .AsNoTracking()
            .Where(l => !l.IsDeleted);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue)
        {
            var lineId = _currentUser.AssignedProductionLineId.Value;
            query = query.Where(l => l.Id == lineId);
        }

        if (plantId.HasValue)
        {
            query = query.Where(l => l.PlantId == plantId.Value);
        }

        return await query
            .OrderBy(l => l.Code)
            .Select(l => new ProductionLineDto(
                l.Id,
                l.PlantId,
                l.Plant.Name,
                l.Code,
                l.Name,
                l.SectorType,
                l.IsActive,
                l.Machines.Count(m => !m.IsDeleted),
                l.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<ProductionLineDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var line = await _context.ProductionLines
            .AsNoTracking()
            .Where(l => !l.IsDeleted && l.Id == id)
            .Select(l => new ProductionLineDto(
                l.Id,
                l.PlantId,
                l.Plant.Name,
                l.Code,
                l.Name,
                l.SectorType,
                l.IsActive,
                l.Machines.Count(m => !m.IsDeleted),
                l.CreatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        var result = line ?? throw new NotFoundException(nameof(ProductionLine), id);

        if (_currentUser.IsOperator && _currentUser.AssignedProductionLineId.HasValue
            && result.Id != _currentUser.AssignedProductionLineId.Value)
        {
            throw new ForbiddenException("Operatör yalnızca atandığı üretim hattına erişebilir.");
        }

        return result;
    }

    public async Task<ProductionLineDto> CreateAsync(CreateProductionLineRequest request, CancellationToken cancellationToken = default)
    {
        var plantExists = await _context.Plants
            .AnyAsync(p => !p.IsDeleted && p.Id == request.PlantId, cancellationToken);
        if (!plantExists)
        {
            throw new NotFoundException(nameof(Plant), request.PlantId);
        }

        var code = request.Code.Trim();
        var exists = await _context.ProductionLines
            .AnyAsync(l => !l.IsDeleted && l.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Production line with code '{code}' already exists.");
        }

        var line = new ProductionLine
        {
            PlantId = request.PlantId,
            Code = code,
            Name = request.Name.Trim(),
            SectorType = request.SectorType.Trim(),
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.ProductionLines.Add(line);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(line.Id, cancellationToken);
    }

    public async Task<ProductionLineDto> UpdateAsync(int id, UpdateProductionLineRequest request, CancellationToken cancellationToken = default)
    {
        var line = await _context.ProductionLines
            .FirstOrDefaultAsync(l => !l.IsDeleted && l.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ProductionLine), id);

        var plantExists = await _context.Plants
            .AnyAsync(p => !p.IsDeleted && p.Id == request.PlantId, cancellationToken);
        if (!plantExists)
        {
            throw new NotFoundException(nameof(Plant), request.PlantId);
        }

        var code = request.Code.Trim();
        var exists = await _context.ProductionLines
            .AnyAsync(l => !l.IsDeleted && l.Id != id && l.Code.ToLower() == code.ToLower(), cancellationToken);
        if (exists)
        {
            throw new ConflictException($"Production line with code '{code}' already exists.");
        }

        line.PlantId = request.PlantId;
        line.Code = code;
        line.Name = request.Name.Trim();
        line.SectorType = request.SectorType.Trim();
        line.IsActive = request.IsActive;
        line.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(line.Id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var line = await _context.ProductionLines
            .FirstOrDefaultAsync(l => !l.IsDeleted && l.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ProductionLine), id);

        line.IsDeleted = true;
        line.IsActive = false;
        line.UpdatedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }
}
