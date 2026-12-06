using SmartQueue.Application.Enums;
using SmartQueue.Application.Exceptions;

namespace SmartQueue.Application.Entities;

public class QueueEntry
{
    public long Id { get; private set; }
    public string Name { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public QueueStatus Status { get; private set; }
    private QueueEntry() { }
    public QueueEntry(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidQueueNameException("Name is required.");
        }

        name = name.Trim();

        if (name.Contains('\0'))
        {
            throw new InvalidQueueNameException("Name cannot contain a null character.");
        }

        if (name.Length > 100)
        {
            throw new InvalidQueueNameException("Name cannot exceed 100 characters.");
        }

        Name = name;
        CreatedAt = DateTime.UtcNow;
        Status = QueueStatus.Waiting;
    }
    public void StartServing()
    {
        if (Status != QueueStatus.Waiting)
        {
            throw new InvalidOperationException(
                "Only waiting customers can be called.");
        }

        Status = QueueStatus.Serving;
    }
    public void Complete()
    {
        if (Status == QueueStatus.Completed)
            return;

        if (Status != QueueStatus.Serving)
        {
            throw new InvalidOperationException(
                "Only serving customers can be completed.");
        }

        Status = QueueStatus.Completed;
    }
    public void Cancel()
    {
        if (Status == QueueStatus.Cancelled)
            return;

        if (Status != QueueStatus.Waiting)
        {
            throw new InvalidOperationException(
                "Only waiting customers can be cancelled.");
        }

        Status = QueueStatus.Cancelled;
    }

}
