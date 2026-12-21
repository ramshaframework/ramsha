using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Default in-memory <see cref="IBootstrapLogger{T}"/> that replays buffered entries once logging is available.
/// </summary>
public class DefaultBootstrapLogger<T> : IBootstrapLogger<T>
{
    private readonly List<BootstrapLogEntry> _entries = new();

    /// <inheritdoc />
    public IDisposable BeginScope<TState>(TState state) where TState : notnull
        => NullScope.Instance;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    /// <inheritdoc />
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        _entries.Add(new BootstrapLogEntry
        {
            LogLevel = logLevel,
            EventId = eventId,
            State = state!,
            Exception = exception,
            Formatter = (s, e) => formatter((TState)s, e)
        });
    }

    /// <inheritdoc />
    public void ReplayTo(ILogger<T> realLogger)
    {
        foreach (var entry in _entries)
        {
            realLogger.Log(entry.LogLevel, entry.EventId, entry.State, entry.Exception, entry.Formatter);
        }
    }

    /// <inheritdoc />
    public void ClearEntries()
    {
        _entries.Clear();
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();
        public void Dispose() { }
    }
}
