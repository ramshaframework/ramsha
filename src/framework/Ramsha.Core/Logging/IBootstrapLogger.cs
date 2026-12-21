using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Buffering logger used during module discovery and bootstrap prior to DI container build.
/// </summary>
public interface IBootstrapLogger<T> : ILogger<T>
{
    /// <summary>Replays all buffered entries into <paramref name="realLogger"/>.</summary>
    void ReplayTo(ILogger<T> realLogger);

    /// <summary>Clears all buffered entries.</summary>
    void ClearEntries();
}
