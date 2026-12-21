namespace Ramsha;

/// <summary>
/// Context passed to <see cref="IShutdownHookContributor.OnShutdown"/> during application shutdown.
/// </summary>
public class ShutdownContext
{
    /// <summary>Gets the scoped service provider created for shutdown.</summary>
    public IServiceProvider ServiceProvider { get; }

    /// <summary>Initializes a new instance of <see cref="ShutdownContext"/>.</summary>
    public ShutdownContext(IServiceProvider serviceProvider)
    {
        ServiceProvider = serviceProvider;
    }
}
