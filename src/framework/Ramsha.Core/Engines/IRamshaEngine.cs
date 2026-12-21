namespace Ramsha;

/// <summary>
/// Base lifecycle contract for Ramsha module engines.
/// </summary>
public interface IRamshaEngine : IModuleContainer
{
    /// <summary>Gets the active service provider once initialized.</summary>
    IServiceProvider ServiceProvider { get; }

    /// <summary>Loads modules and executes prepare/build service phases.</summary>
    Task ConfigureAsync();

    /// <summary>Runs registered shutdown hooks.</summary>
    Task ShutdownAsync();
}
