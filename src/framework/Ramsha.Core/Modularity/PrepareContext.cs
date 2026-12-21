using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Context passed to <see cref="IRamshaModule.Prepare"/> and <see cref="IRamshaModule.PrepareAsync"/>.
/// </summary>
public class PrepareContext(IServiceCollection services)
{
    /// <summary>Queues a pre-configuration action for <typeparamref name="TOptions"/>.</summary>
    public PrepareContext PrepareOptions<TOptions>(Action<TOptions> optionsAction)
        where TOptions : class
    {
        services.PrepareOptions(optionsAction);
        return this;
    }

    /// <summary>Materializes and runs all queued prepare actions for <typeparamref name="TOptions"/>.</summary>
    public TOptions? PrepareOptions<TOptions>()
        where TOptions : class, new()
    {
        return services.ExecutePreparedOptions<TOptions>();
    }
}
