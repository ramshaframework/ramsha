using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Combines <see cref="IRamshaAppEngine"/> and <see cref="IExternalRamshaEngine"/> for apps hosted inside an external container.
/// </summary>
public interface IExternalRamshaAppEngine : IRamshaAppEngine, IExternalRamshaEngine
{
}

/// <summary>
/// Application engine attached to a caller-supplied <see cref="IServiceCollection"/> and <see cref="IServiceProvider"/>.
/// </summary>
public class ExternalRamshaAppEngine : RamshaAppEngine, IExternalRamshaAppEngine
{
    /// <summary>Initializes a new instance of <see cref="ExternalRamshaAppEngine"/>.</summary>
    public ExternalRamshaAppEngine(
        Type startupModuleType,
        IServiceCollection services,
        Action<AppCreationOptions>? optionsAction = null)
        : base(startupModuleType, services, optionsAction)
    {
        services.AddSingleton<IExternalRamshaEngine>(this);
    }

    /// <inheritdoc />
    public async Task Initialize(IServiceProvider serviceProvider)
    {
        InternalSetServiceProvider(serviceProvider);
        await InitializeAsync();
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        base.Dispose();

        if (ServiceProvider is IDisposable disposableServiceProvider)
        {
            disposableServiceProvider.Dispose();
        }
    }

    /// <inheritdoc />
    public void SetServiceProvider(IServiceProvider serviceProvider)
    {
        if (ServiceProvider != null)
        {
            if (ServiceProvider != serviceProvider)
            {
                throw new Exception("Service provider was already set before to another service provider instance.");
            }

            return;
        }

        InternalSetServiceProvider(serviceProvider);
    }
}
