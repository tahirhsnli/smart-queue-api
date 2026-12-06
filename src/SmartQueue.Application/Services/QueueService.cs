using SmartQueue.Application.DTOs;
using SmartQueue.Application.Entities;
using SmartQueue.Application.Enums;
using SmartQueue.Application.Exceptions;
using SmartQueue.Application.Interfaces;

namespace SmartQueue.Application.Services;

public class QueueService(IQueueRepository repository)
    : IQueueService
{
    private static QueueEntryResponse MapToResponse(
        QueueEntry entry,
        long? position = null)
    {
        return new QueueEntryResponse(
            entry.Id,
            entry.Name,
            entry.CreatedAt,
            entry.Status.ToString(),
            position);
    }

    public async Task<QueueEntryResponse> AddAsync(
        CreateQueueEntryRequest request,
        CancellationToken cancellationToken = default)
    {
        var entry = new QueueEntry(request.Name);

        await repository.AddAsync(entry, cancellationToken);

        return await GetByIdAsync(
            entry.Id, cancellationToken);
    }

    public async Task<QueueEntryResponse> GetByIdAsync(
    long id,
    CancellationToken cancellationToken = default)
    {
        var entry = await repository.GetDetailsAsync(
            id, cancellationToken)
            ?? throw new NotFoundException(
                $"Queue entry with ID {id} was not found.");

        return new QueueEntryResponse(
            entry.Id,
            entry.Name,
            entry.CreatedAt,
            entry.Status.ToString(),
            entry.Position);
    }

    public async Task<IReadOnlyList<QueueEntryResponse>> GetWaitingAsync(
        CancellationToken cancellationToken = default)
    {
        var entries = await repository.GetWaitingAsync(
            cancellationToken);

        return entries
            .Select((entry, index) =>
                MapToResponse(entry, (long)index + 1))
            .ToList();
    }

    public async Task<QueueEntryResponse?> CallNextAsync(
    CancellationToken cancellationToken = default)
    {
        var entry = await repository.CallNextAsync(
            cancellationToken);

        return entry is null
            ? null
            : MapToResponse(entry);
    }

    public async Task CancelAsync(
    long id,
    CancellationToken cancellationToken = default)
    {
        var cancelled = await repository.CancelAsync(
            id, cancellationToken);

        if (cancelled)
            return;

        var entry = await repository.GetByIdAsync(
            id, cancellationToken)
            ?? throw new NotFoundException(
                $"Queue entry with ID {id} was not found.");

        if (entry.Status == QueueStatus.Cancelled)
            return;

        throw new ConflictException(
            $"Cannot cancel a queue entry with status '{entry.Status}'.");
    }

    public async Task<QueueEntryResponse> CompleteAsync(
    long id,
    CancellationToken cancellationToken = default)
    {
        var completed = await repository.CompleteAsync(
            id, cancellationToken);

        var entry = await repository.GetByIdAsync(
            id, cancellationToken)
            ?? throw new NotFoundException(
                $"Queue entry with ID {id} was not found.");

        if (completed || entry.Status == QueueStatus.Completed)
            return MapToResponse(entry);

        throw new ConflictException(
            $"Cannot complete a queue entry with status '{entry.Status}'.");
    }
}