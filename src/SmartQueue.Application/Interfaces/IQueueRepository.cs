using SmartQueue.Application.Entities;

namespace SmartQueue.Application.Interfaces;

public interface IQueueRepository
{
    Task<QueueEntry> AddAsync(
        QueueEntry entry,
        CancellationToken cancellationToken = default);

    Task<QueueEntry?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QueueEntry>> GetWaitingAsync(
        CancellationToken cancellationToken = default);

    Task<long?> GetPositionAsync(
        long id,
        CancellationToken cancellationToken = default);

    Task<QueueEntry?> CallNextAsync(
        CancellationToken cancellationToken = default);

    Task<bool> CancelAsync(
        long id,
        CancellationToken cancellationToken = default);

    Task<bool> CompleteAsync(
        long id,
        CancellationToken cancellationToken = default);
}
