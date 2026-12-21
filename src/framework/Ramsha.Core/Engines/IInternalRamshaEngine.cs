namespace Ramsha;

/// <summary>
/// Engine contract for standalone applications that own and build their internal <see cref="IServiceProvider"/>.
/// </summary>
public interface IInternalRamshaEngine : IRamshaEngine
{
    /// <summary>Builds and caches the internal root service provider.</summary>
    IServiceProvider CreateServiceProvider();

    /// <summary>Builds the service provider if needed and runs initialization hooks.</summary>
    Task Initialize();
}
