using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.Machines;
using MesPlatform.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/machines")]
[Authorize]
public sealed class MachinesController : ControllerBase
{
    private readonly IMachineService _machineService;

    public MachinesController(IMachineService machineService)
    {
        _machineService = machineService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MachineDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MachineDto>>> GetAll(
        [FromQuery] int? plantId,
        [FromQuery] int? productionLineId,
        [FromQuery] MachineStatus? status,
        CancellationToken cancellationToken)
    {
        var machines = await _machineService.GetAllAsync(plantId, productionLineId, cancellationToken);
        if (status.HasValue)
        {
            machines = machines.Where(m => m.Status == status.Value).ToList();
        }

        return Ok(machines);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(MachineDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MachineDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var machine = await _machineService.GetByIdAsync(id, cancellationToken);
        return Ok(machine);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(MachineDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MachineDto>> Create(
        [FromBody] CreateMachineRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _machineService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(MachineDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MachineDto>> Update(
        int id,
        [FromBody] UpdateMachineRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _machineService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _machineService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Admin,ProductionManager,Operator")]
    [ProducesResponseType(typeof(MachineDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MachineDto>> UpdateStatus(
        int id,
        [FromBody] UpdateMachineStatusRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _machineService.UpdateStatusAsync(id, request, cancellationToken);
        return Ok(updated);
    }
}
