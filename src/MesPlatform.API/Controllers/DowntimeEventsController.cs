using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Downtimes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/downtimes")]
[Authorize]
public sealed class DowntimeEventsController : ControllerBase
{
    private readonly IDowntimeService _downtimeService;

    public DowntimeEventsController(IDowntimeService downtimeService)
    {
        _downtimeService = downtimeService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DowntimeEventDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DowntimeEventDto>>> GetAll(
        [FromQuery] int? machineId,
        [FromQuery] int? productionLineId,
        [FromQuery] bool? onlyOpen,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        var events = await _downtimeService.GetAllAsync(
            machineId,
            productionLineId,
            onlyOpen,
            fromUtc,
            toUtc,
            cancellationToken);

        return Ok(events);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(DowntimeEventDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DowntimeEventDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var downtimeEvent = await _downtimeService.GetByIdAsync(id, cancellationToken);
        return Ok(downtimeEvent);
    }

    [HttpPatch("{id:int}/assign-reason")]
    [Authorize(Roles = "Admin,ProductionManager,Operator")]
    [ProducesResponseType(typeof(DowntimeEventDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DowntimeEventDto>> AssignReason(
        int id,
        [FromBody] AssignDowntimeReasonRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _downtimeService.AssignReasonAsync(id, request, cancellationToken);
        return Ok(updated);
    }
}
