using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Creates and replays <see cref="IBootstrapLogger{T}"/> instances during application startup.
/// </summary>
public interface IBootstrapLoggerFactory
{
    /// <summary>Gets or creates a bootstrap logger for category <typeparamref name="T"/>.</summary>
    IBootstrapLogger<T> Create<T>();

    /// <summary>Replays buffered logs from all categories into <paramref name="realFactory"/>.</summary>
    void ReplayAll(ILoggerFactory realFactory);
}
