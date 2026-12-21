namespace Ramsha;

/// <summary>
/// Diagnostic context metadata optionally attached to an error result.
/// </summary>
public record RamshaErrorContext(
    string? CorrelationId = null,
    ErrorExceptionMeta? ExceptionMeta = null,
    string? SourceName = null,
    object? Source = null,
    object? Sender = null,
    object? Data = null
);
