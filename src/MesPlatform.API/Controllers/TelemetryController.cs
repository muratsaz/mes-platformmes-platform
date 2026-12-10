using MesPlatform.API.Filters;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Telemetry;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/telemetry")]
public sealed class TelemetryController : ControllerBase
{
    private readonly ITelemetryService _telemetryService;

    public TelemetryController(ITelemetryService telemetryService)
    {
        _telemetryService = telemetryService;
    }

    [HttpPost("ingest")]
    [SimulatorApiKey]
    [ProducesResponseType(typeof(MachineLiveStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MachineLiveStateDto>> Ingest(
        [FromBody] TelemetryIngestRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _telemetryService.IngestAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("ingest/batch")]
    [SimulatorApiKey]
    [ProducesResponseType(typeof(IReadOnlyList<MachineLiveStateDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<MachineLiveStateDto>>> IngestBatch(
        [FromBody] BatchTelemetryIngestRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _telemetryService.IngestBatchAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("live")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<MachineLiveStateDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MachineLiveStateDto>>> GetLive(
        [FromQuery] int? plantId,
        [FromQuery] int? productionLineId,
        CancellationToken cancellationToken)
    {
        var result = await _telemetryService.GetLiveStatesAsync(plantId, productionLineId, cancellationToken);
        return Ok(result);
    }

    [HttpGet("machines/{machineId:int}")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<TelemetryPointDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<TelemetryPointDto>>> GetMachineHistory(
        int machineId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await _telemetryService.GetMachineHistoryAsync(
            machineId,
            fromUtc,
            toUtc,
            limit,
            cancellationToken);

        return Ok(result);
    }
}
