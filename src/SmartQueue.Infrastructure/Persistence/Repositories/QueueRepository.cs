using Microsoft.EntityFrameworkCore;
using SmartQueue.Application.Entities;
using SmartQueue.Application.Enums;
using SmartQueue.Application.Interfaces;
using SmartQueue.Application.Models;

namespace SmartQueue.Infrastructure.Persistence.Repositories;

public class QueueRepository(QueueDbContext context)
    : IQueueRepository
{
    public async Task<QueueEntry> AddAsync(
        QueueEntry entry,
        CancellationToken cancellationToken = default)
    {
        context.QueueEntries.Add(entry);

        await context.SaveChangesAsync(cancellationToken);

        return entry;
    }

    public async Task<QueueEntry?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        return await context.QueueEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);
    }

    public async Task<IReadOnlyList<QueueEntry>> GetWaitingAsync(
        CancellationToken cancellationToken = default)
    {
        return await context.QueueEntries
            .AsNoTracking()
            .Where(x => x.Status == QueueStatus.Waiting)
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<QueueEntryDetails?> GetDetailsAsync(
    long id,
    CancellationToken cancellationToken = default)
    {
        return await context.QueueEntries
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new QueueEntryDetails(
                x.Id,
                x.Name,
                x.CreatedAt,
                x.Status,
                x.Status == QueueStatus.Waiting
                    ? context.QueueEntries.LongCount(q =>
                        q.Status == QueueStatus.Waiting &&
                        q.Id < x.Id) + 1
                    : (long?)null))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<QueueEntry?> CallNextAsync(
    CancellationToken cancellationToken = default)
    {
        const string sql = """
        WITH next_entry AS (
            SELECT id
            FROM queue_entries
            WHERE status = 'Waiting'
            ORDER BY id
            LIMIT 1
            FOR UPDATE SKIP LOCKED
        )
        UPDATE queue_entries AS q
        SET status = 'Serving'
        FROM next_entry
        WHERE q.id = next_entry.id
        RETURNING q.*;
        """;

        var entries = await context.QueueEntries
            .FromSqlRaw(sql)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return entries.SingleOrDefault();
    }

    public async Task<bool> CancelAsync(
    long id,
    CancellationToken cancellationToken = default)
    {
        var affectedRows = await context.QueueEntries
            .Where(x => x.Id == id &&
                        x.Status == QueueStatus.Waiting)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.Status,
                    QueueStatus.Cancelled),
                cancellationToken);

        return affectedRows > 0;
    }

    public async Task<bool> CompleteAsync(
    long id,
    CancellationToken cancellationToken = default)
    {
        var affectedRows = await context.QueueEntries
            .Where(x => x.Id == id &&
                        x.Status == QueueStatus.Serving)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.Status,
                    QueueStatus.Completed),
                cancellationToken);

        return affectedRows > 0;
    }
}
