namespace Ramsha;

/// <summary>
/// Context passed to <see cref="IInitHookContributor.OnInitialize"/> during application startup.
/// </summary>
public class InitContext
{
    /// <summary>Gets or sets the scoped service provider created for initialization.</summary>
    public IServiceProvider ServiceProvider { get; set; }

    /// <summary>Initializes a new instance of <see cref="InitContext"/>.</summary>
    public InitContext(IServiceProvider serviceProvider)
    {
        ServiceProvider = serviceProvider;
    }
}
