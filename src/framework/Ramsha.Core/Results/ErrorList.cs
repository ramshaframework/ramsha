namespace Ramsha;

/// <summary>
/// Lightweight list of plain error message strings with an optional correlation identifier.
/// </summary>
public record ErrorList(IEnumerable<string> ErrorMessages, string? CorrelationId = null);
