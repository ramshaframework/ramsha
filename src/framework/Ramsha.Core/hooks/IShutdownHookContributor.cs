namespace Ramsha;

/// <summary>
/// Contributor invoked during application shutdown.
/// </summary>
public interface IShutdownHookContributor
{
    /// <summary>Runs shutdown logic using <paramref name="context"/>.</summary>
    Task OnShutdown(ShutdownContext context);
}
