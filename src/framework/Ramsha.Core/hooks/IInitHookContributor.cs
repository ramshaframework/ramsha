namespace Ramsha;

/// <summary>
/// Contributor invoked during application initialization after the DI container is built.
/// </summary>
public interface IInitHookContributor
{
    /// <summary>Runs initialization logic using <paramref name="context"/>.</summary>
    Task OnInitialize(InitContext context);
}
