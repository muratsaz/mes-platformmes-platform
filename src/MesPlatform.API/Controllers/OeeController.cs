using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Oee;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/oee")]
[Authorize]
public sealed class OeeController : ControllerBase
{
    private readonly IOeeService _oeeService;

    public OeeController(IOeeService oeeService)
    {
        _oeeService = oeeService;
    }

    [HttpGet("machine/{machineId:int}")]
    [ProducesResponseType(typeof(MachineOeeReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MachineOeeReportDto>> GetMachineOee(
        int machineId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        var report = await _oeeService.GetMachineOeeAsync(machineId, fromUtc, toUtc, cancellationToken);
        return Ok(report);
    }

    [HttpGet("line/{productionLineId:int}")]
    [ProducesResponseType(typeof(LineOeeReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LineOeeReportDto>> GetLineOee(
        int productionLineId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        var report = await _oeeService.GetLineOeeAsync(productionLineId, fromUtc, toUtc, cancellationToken);
        return Ok(report);
    }

    [HttpGet("work-order/{workOrderId:int}")]
    [ProducesResponseType(typeof(WorkOrderOeeReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkOrderOeeReportDto>> GetWorkOrderOee(
        int workOrderId,
        CancellationToken cancellationToken)
    {
        var report = await _oeeService.GetWorkOrderOeeAsync(workOrderId, cancellationToken);
        return Ok(report);
    }

    [HttpGet("shifts")]
    [ProducesResponseType(typeof(IReadOnlyList<ShiftOeeBreakdownDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ShiftOeeBreakdownDto>>> GetShiftBreakdown(
        [FromQuery] DateOnly? date,
        [FromQuery] int? plantId,
        [FromQuery] int? productionLineId,
        [FromQuery] int? machineId,
        CancellationToken cancellationToken)
    {
        var breakdown = await _oeeService.GetShiftBreakdownAsync(
            date,
            plantId,
            productionLineId,
            machineId,
            cancellationToken);

        return Ok(breakdown);
    }
}
