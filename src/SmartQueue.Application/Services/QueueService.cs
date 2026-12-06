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
        var entry = await repository.GetByIdAsync(
            id, cancellationToken)
            ?? throw new NotFoundException(
                $"Queue entry with ID {id} was not found.");

        long? position = null;

        if (entry.Status == QueueStatus.Waiting)
        {
            position = await repository.GetPositionAsync(
                id, cancellationToken);
        }

        return MapToResponse(entry, position);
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

    public Task<QueueEntryResponse?> CallNextAsync(
        CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public Task CancelAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    public Task<QueueEntryResponse> CompleteAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}