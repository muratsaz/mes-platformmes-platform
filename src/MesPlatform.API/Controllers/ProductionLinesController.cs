using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.ProductionLines;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/production-lines")]
[Authorize]
public sealed class ProductionLinesController : ControllerBase
{
    private readonly IProductionLineService _productionLineService;

    public ProductionLinesController(IProductionLineService productionLineService)
    {
        _productionLineService = productionLineService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProductionLineDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductionLineDto>>> GetAll(
        [FromQuery] int? plantId,
        CancellationToken cancellationToken)
    {
        var lines = await _productionLineService.GetAllAsync(plantId, cancellationToken);
        return Ok(lines);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ProductionLineDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductionLineDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var line = await _productionLineService.GetByIdAsync(id, cancellationToken);
        return Ok(line);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ProductionLineDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductionLineDto>> Create(
        [FromBody] CreateProductionLineRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _productionLineService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ProductionLineDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductionLineDto>> Update(
        int id,
        [FromBody] UpdateProductionLineRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _productionLineService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _productionLineService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
