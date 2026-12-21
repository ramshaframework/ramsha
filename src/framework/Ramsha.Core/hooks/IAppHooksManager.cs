namespace Ramsha;

/// <summary>
/// Orchestrates execution of registered application initialization and shutdown hook contributors.
/// </summary>
public interface IRamshaHooksManager
{
    /// <summary>Executes all registered initialization hooks.</summary>
    Task Initialize(InitContext context);

    /// <summary>Executes all registered shutdown hooks.</summary>
    Task Shutdown(ShutdownContext context);
}
