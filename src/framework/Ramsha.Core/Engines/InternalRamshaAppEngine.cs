using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Combines <see cref="IRamshaAppEngine"/> and <see cref="IInternalRamshaEngine"/> for self-hosted applications.
/// </summary>
public interface IInternalRamshaAppEngine : IRamshaAppEngine, IInternalRamshaEngine
{
}

/// <summary>
/// Standalone application engine that creates and owns its own <see cref="IServiceCollection"/> and root scope.
/// </summary>
public class InternalRamshaAppEngine : RamshaAppEngine, IInternalRamshaAppEngine
{
    /// <summary>Gets the root service scope created by <see cref="CreateServiceProvider"/>.</summary>
    public IServiceScope? ServiceScope { get; private set; }

    /// <summary>Initializes a new instance of <see cref="InternalRamshaAppEngine"/>.</summary>
    public InternalRamshaAppEngine(
        Type startupModuleType,
        Action<AppCreationOptions>? optionsAction = null)
        : this(startupModuleType, new ServiceCollection(), optionsAction)
    {
    }

    private InternalRamshaAppEngine(
        Type startupModuleType,
        IServiceCollection services,
        Action<AppCreationOptions>? optionsAction = null)
        : base(startupModuleType, services, optionsAction)
    {
        Services.AddSingleton<IInternalRamshaEngine>(this);
    }

    /// <inheritdoc />
    public IServiceProvider CreateServiceProvider()
    {
        if (ServiceProvider != null)
        {
            return ServiceProvider;
        }

        ServiceScope = Services.BuildServiceProviderFromFactory().CreateScope();
        InternalSetServiceProvider(ServiceScope.ServiceProvider);

        return ServiceProvider!;
    }

    /// <inheritdoc />
    public async Task Initialize()
    {
        CreateServiceProvider();
        await InitializeAsync();
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        base.Dispose();
        ServiceScope?.Dispose();
    }
}
