namespace MiniMarket.Application;

public sealed class OperationConflictException(string message) : InvalidOperationException(message);
