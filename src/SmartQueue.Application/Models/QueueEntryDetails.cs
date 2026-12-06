using SmartQueue.Application.Enums;

namespace SmartQueue.Application.Models;

public record QueueEntryDetails(
    long Id,
    string Name,
    DateTime CreatedAt,
    QueueStatus Status,
    long? Position);