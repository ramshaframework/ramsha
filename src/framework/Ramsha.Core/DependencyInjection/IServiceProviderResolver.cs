using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Extension hook allowing custom service resolution before falling back to the underlying container.
/// </summary>
public interface IServiceProviderResolver
{
    /// <summary>Attempts to resolve <paramref name="serviceType"/> with optional <paramref name="serviceKey"/>.</summary>
    object? Resolve(IKeyedServiceProvider serviceProvider, Type serviceType, object? serviceKey);
}
