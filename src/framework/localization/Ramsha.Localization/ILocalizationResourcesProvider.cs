namespace Ramsha.Localization;

/// <summary>
/// Provides access to all registered localization resource definitions.
/// </summary>
public interface IResourcesDefinitionsProvider
{
    /// <summary>
    /// Returns all known localization resource definitions.
    /// </summary>
    Task<IReadOnlyList<ResourceDefinition>> GetAllResourcesAsync();
}
