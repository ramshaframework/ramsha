using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Unified service provider interface supporting keyed resolution, capability checks, required lookups, and scope creation.
/// </summary>
public interface IRamshaServiceProvider : IKeyedServiceProvider, IServiceProviderIsService, IServiceProviderIsKeyedService, ISupportRequiredService, IServiceScopeFactory
{
}
