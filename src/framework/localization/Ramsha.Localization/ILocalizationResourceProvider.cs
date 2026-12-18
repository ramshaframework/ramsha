namespace Ramsha.Localization;


public interface ILocalizationResourceStore
{
    string GetName();

    /// <summary>Whether values are runtime overrides rather than static resource definitions.</summary>
    bool IsDynamic => false;

    Task FillAsync(
        Dictionary<string, string> result,
        ResourceDefinition rootResource,
        IReadOnlyList<ResourceDefinition> resourceHierarchy,
        string culture,
        CancellationToken cancellationToken = default);
}

public abstract class LocalizationResourceStore(string name) : ILocalizationResourceStore
{
    public string GetName() => name;
    public virtual bool IsDynamic => false;
    public abstract Task FillAsync(Dictionary<string, string> result, ResourceDefinition rootResource, IReadOnlyList<ResourceDefinition> resourceHierarchy, string culture, CancellationToken cancellationToken = default);
}


/// <summary>Optional cache-hit preparation for stores with external change signals.
/// Called before a resource cache lookup, even when FillAsync will not run.</summary>
public interface ILocalizationResourceChangeTracker
{
    void Watch(IReadOnlyList<ResourceDefinition> resources);
}
