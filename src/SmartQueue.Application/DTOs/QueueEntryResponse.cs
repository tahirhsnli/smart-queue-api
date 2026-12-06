namespace SmartQueue.Application.DTOs;

public record QueueEntryResponse(
    long Id,
    string Name,
    DateTime CreatedAt,
    string Status,
    long? Position);