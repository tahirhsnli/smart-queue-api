namespace SmartQueue.Application.Exceptions;

public sealed class InvalidQueueNameException(string message)
    : ArgumentException(message, "name") { }
