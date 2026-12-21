using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Context passed to <see cref="IRamshaModule.BuildServices"/> and <see cref="IRamshaModule.BuildServicesAsync"/>.
/// </summary>
public class BuildServicesContext(IServiceCollection services)
{
    /// <summary>Gets the application's service collection.</summary>
    public IServiceCollection Services { get; } = services;

    /// <summary>Gets the application configuration resolved lazily from <see cref="Services"/>.</summary>
    public IConfiguration Configuration => _config ??= Services.GetConfiguration();

    private IConfiguration? _config;

    /// <summary>Configures options of type <typeparamref name="TOptions"/> against <see cref="Services"/>.</summary>
    public void Configure<TOptions>(Action<TOptions> optionsAction)
        where TOptions : class
    {
        Services.Configure(optionsAction);
    }
}
