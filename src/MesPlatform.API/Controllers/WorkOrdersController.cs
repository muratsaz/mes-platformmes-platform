using MesPlatform.Application.Common.Interfaces;
using MesPlatform.Application.DTOs.WorkOrders;
using MesPlatform.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MesPlatform.API.Controllers;

[ApiController]
[Route("api/work-orders")]
[Authorize]
public sealed class WorkOrdersController : ControllerBase
{
    private readonly IWorkOrderService _workOrderService;

    public WorkOrdersController(IWorkOrderService workOrderService)
    {
        _workOrderService = workOrderService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<WorkOrderDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WorkOrderDto>>> GetAll(
        [FromQuery] int? machineId,
        [FromQuery] WorkOrderStatus? status,
        [FromQuery] int? shiftId,
        CancellationToken cancellationToken)
    {
        var orders = await _workOrderService.GetAllAsync(machineId, status, cancellationToken);
        if (shiftId.HasValue)
        {
            orders = orders.Where(w => w.ShiftId == shiftId.Value).ToList();
        }

        return Ok(orders);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(WorkOrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkOrderDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var order = await _workOrderService.GetByIdAsync(id, cancellationToken);
        return Ok(order);
    }

    [HttpPost]
    [Authorize(Roles = "Admin,ProductionManager")]
    [ProducesResponseType(typeof(WorkOrderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderDto>> Create(
        [FromBody] CreateWorkOrderRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _workOrderService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,ProductionManager")]
    [ProducesResponseType(typeof(WorkOrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderDto>> Update(
        int id,
        [FromBody] UpdateWorkOrderRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _workOrderService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,ProductionManager")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _workOrderService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Admin,ProductionManager,Operator")]
    [ProducesResponseType(typeof(WorkOrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<WorkOrderDto>> UpdateStatus(
        int id,
        [FromBody] UpdateWorkOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _workOrderService.UpdateStatusAsync(id, request, cancellationToken);
        return Ok(updated);
    }
}
