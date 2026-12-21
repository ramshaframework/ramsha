using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Buffered log entry captured before the real logging infrastructure is initialized.
/// </summary>
public class BootstrapLogEntry
{
    /// <summary>Gets or sets the log severity level.</summary>
    public LogLevel LogLevel { get; set; }

    /// <summary>Gets or sets the log event identifier.</summary>
    public EventId EventId { get; set; }

    /// <summary>Gets or sets the structured log state payload.</summary>
    public object State { get; set; } = null!;

    /// <summary>Gets or sets the optional exception associated with the entry.</summary>
    public Exception? Exception { get; set; }

    /// <summary>Gets or sets the deferred message formatter delegate.</summary>
    public Func<object, Exception?, string> Formatter { get; set; } = null!;
}
