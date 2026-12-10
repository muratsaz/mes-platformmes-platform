using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Alerts;
using MesPlatform.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/alerts")]
[Authorize]
public sealed class AlertsController : ControllerBase
{
    private readonly IAlertService _alertService;

    public AlertsController(IAlertService alertService)
    {
        _alertService = alertService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AlertDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AlertDto>>> GetAll(
        [FromQuery] int? machineId,
        [FromQuery] AlertSeverity? severity,
        [FromQuery] AlertStatus? status,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        var alerts = await _alertService.GetAllAsync(
            machineId,
            severity,
            status,
            fromUtc,
            toUtc,
            cancellationToken);

        return Ok(alerts);
    }

    [HttpPatch("{id:int}/acknowledge")]
    [Authorize(Roles = "Admin,ProductionManager,Operator")]
    [ProducesResponseType(typeof(AlertDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AlertDto>> Acknowledge(int id, CancellationToken cancellationToken)
    {
        var updated = await _alertService.AcknowledgeAsync(id, cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:int}/resolve")]
    [Authorize(Roles = "Admin,ProductionManager,Operator")]
    [ProducesResponseType(typeof(AlertDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AlertDto>> Resolve(int id, CancellationToken cancellationToken)
    {
        var updated = await _alertService.ResolveAsync(id, cancellationToken);
        return Ok(updated);
    }
}
