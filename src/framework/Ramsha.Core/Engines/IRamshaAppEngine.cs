using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Contract for Ramsha application engines exposing startup module metadata and the service collection.
/// </summary>
public interface IRamshaAppEngine : IRamshaEngine, IAppInfoAccessor, IDisposable
{
    /// <summary>Gets the root startup module type.</summary>
    Type StartupModuleType { get; }

    /// <summary>Gets the application's service collection.</summary>
    IServiceCollection Services { get; }
}
