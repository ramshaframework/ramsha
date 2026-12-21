using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ramsha.AspNetCore;

/// <summary>
/// Extension methods for integrating Ramsha's service provider factory with <see cref="IHostBuilder"/>.
/// </summary>
public static class HostBuilderExtensions
{
    /// <summary>
    /// Configures the host to use <see cref="RamshaServiceProviderFactory"/> for dependency injection.
    /// </summary>
    public static IHostBuilder UseRamshaServiceProvider(
        this IHostBuilder builder,
        ServiceProviderOptions? options = null,
        IServiceProviderResolver? resolver = null)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));
        var serviceProviderFactory = new RamshaServiceProviderFactory(
            options ?? RamshaServiceProviderFactory.DefaultServiceProviderOptions,
            resolver);
        return builder.UseServiceProviderFactory(serviceProviderFactory);
    }
}
