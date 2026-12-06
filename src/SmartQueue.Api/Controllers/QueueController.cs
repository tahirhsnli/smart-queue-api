using Microsoft.AspNetCore.Mvc;
using SmartQueue.Application.DTOs;
using SmartQueue.Application.Interfaces;

namespace SmartQueue.Api.Controllers;

[ApiController]
[Route("api/queue")]
public class QueueController(IQueueService service)
    : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<QueueEntryResponse>> Add(
        [FromBody] CreateQueueEntryRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.AddAsync(
            request, cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Id },
            result);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<QueueEntryResponse>>> GetWaiting(
        CancellationToken cancellationToken)
    {
        var result = await service.GetWaitingAsync(
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<QueueEntryResponse>> GetById(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await service.GetByIdAsync(
            id, cancellationToken);

        return Ok(result);
    }

    [HttpPost("next")]
    public async Task<ActionResult<QueueEntryResponse>> CallNext(
        CancellationToken cancellationToken)
    {
        var result = await service.CallNextAsync(
            cancellationToken);

        if (result is null)
            return NoContent();

        return Ok(result);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Cancel(
        long id,
        CancellationToken cancellationToken)
    {
        await service.CancelAsync(
            id, cancellationToken);

        return NoContent();
    }

    [HttpPost("{id:long}/complete")]
    public async Task<ActionResult<QueueEntryResponse>> Complete(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await service.CompleteAsync(
            id, cancellationToken);

        return Ok(result);
    }
}