using MesPlatform.API.Filters;
using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Telemetry;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/simulator")]
public sealed class SimulatorController : ControllerBase
{
    private readonly ITelemetryService _telemetryService;
    private readonly IMachineService _machineService;
    private readonly ISimulatorCommandQueue _commandQueue;

    public SimulatorController(
        ITelemetryService telemetryService,
        IMachineService machineService,
        ISimulatorCommandQueue commandQueue)
    {
        _telemetryService = telemetryService;
        _machineService = machineService;
        _commandQueue = commandQueue;
    }

    [HttpGet("machines")]
    [SimulatorApiKey]
    [ProducesResponseType(typeof(IReadOnlyList<SimulatorMachineInfoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<SimulatorMachineInfoDto>>> GetMachines(
        CancellationToken cancellationToken)
    {
        var result = await _telemetryService.GetSimulatorMachinesAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("commands")]
    [SimulatorApiKey]
    [ProducesResponseType(typeof(IReadOnlyList<SimulatorCommandDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<IReadOnlyList<SimulatorCommandDto>> GetCommands()
    {
        return Ok(_commandQueue.DequeueAll());
    }

    [HttpPost("trigger")]
    [Authorize(Roles = "Admin,ProductionManager")]
    [ProducesResponseType(typeof(SimulatorCommandDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SimulatorCommandDto>> Trigger(
        [FromBody] SimulatorTriggerRequest request,
        CancellationToken cancellationToken)
    {
        var machine = await _machineService.GetByIdAsync(request.MachineId, cancellationToken);

        var command = new SimulatorCommandDto(
            machine.Id,
            machine.Code,
            request.Scenario,
            request.DurationSeconds,
            DateTime.UtcNow);

        _commandQueue.Enqueue(command);

        return Accepted(command);
    }

    [HttpGet("pending-commands")]
    [Authorize(Roles = "Admin,ProductionManager")]
    [ProducesResponseType(typeof(IReadOnlyList<SimulatorCommandDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<SimulatorCommandDto>> GetPendingCommands()
    {
        return Ok(_commandQueue.PeekAll());
    }
}
