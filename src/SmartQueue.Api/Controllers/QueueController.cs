using Microsoft.AspNetCore.Mvc;
using SmartQueue.Application.DTOs;
using SmartQueue.Application.Interfaces;

namespace SmartQueue.Api.Controllers;

[ApiController]
[Route("api/queue")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public class QueueController(IQueueService service)
    : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<QueueEntryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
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
    [ProducesResponseType<IReadOnlyList<QueueEntryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QueueEntryResponse>>> GetWaiting(
        CancellationToken cancellationToken)
    {
        var result = await service.GetWaitingAsync(
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType<QueueEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<QueueEntryResponse>> GetById(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await service.GetByIdAsync(
            id, cancellationToken);

        return Ok(result);
    }

    [HttpPost("next")]
    [ProducesResponseType<QueueEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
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
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Cancel(
        long id,
        CancellationToken cancellationToken)
    {
        await service.CancelAsync(
            id, cancellationToken);

        return NoContent();
    }

    [HttpPost("{id:long}/complete")]
    [ProducesResponseType<QueueEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<QueueEntryResponse>> Complete(
        long id,
        CancellationToken cancellationToken)
    {
        var result = await service.CompleteAsync(
            id, cancellationToken);

        return Ok(result);
    }
}
