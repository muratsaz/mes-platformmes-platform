using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Plants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/plants")]
[Authorize]
public sealed class PlantsController : ControllerBase
{
    private readonly IPlantService _plantService;

    public PlantsController(IPlantService plantService)
    {
        _plantService = plantService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PlantDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlantDto>>> GetAll(CancellationToken cancellationToken)
    {
        var plants = await _plantService.GetAllAsync(cancellationToken);
        return Ok(plants);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(PlantDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var plant = await _plantService.GetByIdAsync(id, cancellationToken);
        return Ok(plant);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(PlantDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlantDto>> Create(
        [FromBody] CreatePlantRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _plantService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(PlantDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlantDto>> Update(
        int id,
        [FromBody] UpdatePlantRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _plantService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _plantService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
