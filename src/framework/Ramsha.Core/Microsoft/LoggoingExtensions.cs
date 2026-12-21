using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Ramsha;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Logging extension helpers for accessing bootstrap loggers from <see cref="IServiceCollection"/>.
/// </summary>
public static class LoggingExtensions
{
    /// <summary>Returns the registered bootstrap logger for <typeparamref name="T"/>, or <see cref="NullLogger{T}.Instance"/>.</summary>
    public static ILogger<T> GetBootstrapLogger<T>(this IServiceCollection services)
    {
        var loggerFactory = services.GetSingletonInstanceOrNull<IBootstrapLoggerFactory>();
        return loggerFactory == null ? NullLogger<T>.Instance : loggerFactory.Create<T>();
    }
}
