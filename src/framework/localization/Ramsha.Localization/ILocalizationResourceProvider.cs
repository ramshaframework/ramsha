namespace Ramsha.Localization;

/// <summary>
/// Supplies localized key/value entries for a resource hierarchy and culture.
/// </summary>
public interface ILocalizationResourceStore
{
    /// <summary>
    /// Gets the unique logical name identifying this store.
    /// </summary>
    string GetName();

    /// <summary>
    /// Whether values are runtime overrides rather than static resource definitions.
    /// </summary>
    bool IsDynamic => false;

    /// <summary>
    /// Populates <paramref name="result"/> with localized entries for the specified resource hierarchy and culture.
    /// </summary>
    /// <param name="result">The dictionary to populate or override with localized key/value pairs.</param>
    /// <param name="rootResource">The root resource being loaded.</param>
    /// <param name="resourceHierarchy">The ordered resource hierarchy (parents first).</param>
    /// <param name="culture">The culture name to load.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task FillAsync(
        Dictionary<string, string> result,
        ResourceDefinition rootResource,
        IReadOnlyList<ResourceDefinition> resourceHierarchy,
        string culture,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Convenience base class for <see cref="ILocalizationResourceStore"/> implementations.
/// </summary>
/// <param name="name">The unique logical name of this store.</param>
public abstract class LocalizationResourceStore(string name) : ILocalizationResourceStore
{
    /// <inheritdoc />
    public string GetName() => name;

    /// <inheritdoc />
    public virtual bool IsDynamic => false;

    /// <inheritdoc />
    public abstract Task FillAsync(
        Dictionary<string, string> result,
        ResourceDefinition rootResource,
        IReadOnlyList<ResourceDefinition> resourceHierarchy,
        string culture,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Optional cache-hit preparation for stores with external change signals.
/// Called before a resource cache lookup, even when <see cref="ILocalizationResourceStore.FillAsync"/> will not run.
/// </summary>
public interface ILocalizationResourceChangeTracker
{
    /// <summary>
    /// Ensures change monitoring is active for the specified <paramref name="resources"/>.
    /// </summary>
    /// <param name="resources">The resource definitions to watch for changes.</param>
    void Watch(IReadOnlyList<ResourceDefinition> resources);
}
