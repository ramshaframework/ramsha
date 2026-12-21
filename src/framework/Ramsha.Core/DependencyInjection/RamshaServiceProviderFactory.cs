using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// <see cref="IServiceProviderFactory{TContainerBuilder}"/> producing a <see cref="RamshaServiceProvider"/> with hook and resolver support.
/// </summary>
public class RamshaServiceProviderFactory : IServiceProviderFactory<IServiceCollection>
{
    /// <summary>Default provider validation options used when none are explicitly supplied.</summary>
    public static readonly ServiceProviderOptions DefaultServiceProviderOptions = new() { ValidateOnBuild = true, ValidateScopes = true };

    private IServiceProvider? _serviceProvider;
    private readonly IServiceProviderResolver? _resolver;
    private readonly ServiceProviderOptions? _options;

    /// <summary>Initializes a new instance of <see cref="RamshaServiceProviderFactory"/>.</summary>
    public RamshaServiceProviderFactory(ServiceProviderOptions? options = null, IServiceProviderResolver? resolver = null)
    {
        _options = options;
        _resolver = resolver;
    }

    /// <inheritdoc />
    public IServiceCollection CreateBuilder(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services, nameof(services));
        return services;
    }

    /// <inheritdoc />
    public IServiceProvider CreateServiceProvider(IServiceCollection containerBuilder)
    {
        ArgumentNullException.ThrowIfNull(containerBuilder, nameof(containerBuilder));
        return _serviceProvider is null
            ? _serviceProvider = new RamshaServiceProvider(containerBuilder, _options, _resolver)
            : _serviceProvider;
    }
}
