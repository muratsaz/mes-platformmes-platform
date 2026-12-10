using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.DowntimeReasons;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/downtime-reasons")]
[Authorize]
public sealed class DowntimeReasonsController : ControllerBase
{
    private readonly IDowntimeReasonService _downtimeReasonService;

    public DowntimeReasonsController(IDowntimeReasonService downtimeReasonService)
    {
        _downtimeReasonService = downtimeReasonService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DowntimeReasonDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DowntimeReasonDto>>> GetAll(CancellationToken cancellationToken)
    {
        var reasons = await _downtimeReasonService.GetAllAsync(cancellationToken);
        return Ok(reasons);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(DowntimeReasonDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DowntimeReasonDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var reason = await _downtimeReasonService.GetByIdAsync(id, cancellationToken);
        return Ok(reason);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(DowntimeReasonDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DowntimeReasonDto>> Create(
        [FromBody] CreateDowntimeReasonRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _downtimeReasonService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(DowntimeReasonDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DowntimeReasonDto>> Update(
        int id,
        [FromBody] UpdateDowntimeReasonRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _downtimeReasonService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _downtimeReasonService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
