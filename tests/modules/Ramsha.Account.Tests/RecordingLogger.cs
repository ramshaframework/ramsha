using Microsoft.Extensions.Logging;

namespace Ramsha.Tests;

internal sealed class RecordingLogger<T> : ILogger<T>
{
    public List<(EventId Event, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => Entries.Add((eventId, formatter(state, exception)));
}
