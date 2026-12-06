using SmartQueue.Application.DTOs;

namespace SmartQueue.Application.Interfaces;

public interface IQueueService
{
    Task<QueueEntryResponse> AddAsync(
        CreateQueueEntryRequest request,
        CancellationToken cancellationToken = default);

    Task<QueueEntryResponse> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QueueEntryResponse>> GetWaitingAsync(
        CancellationToken cancellationToken = default);

    Task<QueueEntryResponse?> CallNextAsync(
        CancellationToken cancellationToken = default);

    Task CancelAsync(
        long id,
        CancellationToken cancellationToken = default);

    Task<QueueEntryResponse> CompleteAsync(
        long id,
        CancellationToken cancellationToken = default);
}