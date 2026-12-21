using System.Reflection;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// Metadata and fluent configuration for a single localization resource.
/// </summary>
public class ResourceDefinition
{
    private readonly List<string> _stores = [];
    private readonly List<string> _extends = [];

    /// <summary>
    /// Gets the unique logical name of the resource.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// Gets the optional relative folder path containing the resource's JSON files.
    /// </summary>
    public string? Path { get; private set; }

    /// <summary>
    /// Whether this resource's texts are safe for client delivery. False unless explicitly opted in.
    /// </summary>
    public bool IsClient { get; private set; }

    internal Assembly? EmbeddedJsonAssembly { get; private set; }
    internal string? EmbeddedJsonPrefix { get; private set; }

    /// <summary>
    /// Gets the optional allowlist of resource store names. When empty, all registered stores participate.
    /// </summary>
    public IReadOnlyList<string> Stores => _stores.AsReadOnly();

    /// <summary>
    /// Gets the names of base resources extended by this resource.
    /// </summary>
    public IReadOnlyList<string> Extends => _extends.AsReadOnly();

    internal ResourceDefinition(string name)
    {
        Name = name;
    }

    /// <summary>
    /// Classify this resource at its owning module. Does not opt in its ancestors.
    /// </summary>
    /// <param name="expose">Whether to expose the resource to client endpoints.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition ExposeToClient(bool expose = true)
    {
        IsClient = expose;
        return this;
    }

    /// <summary>
    /// Loads culture JSON from the marker assembly before this resource's physical
    /// JSON files. Prefix is the manifest name without the culture/file suffix.
    /// </summary>
    /// <typeparam name="TAssemblyMarker">Any type in the assembly containing embedded JSON resources.</typeparam>
    /// <param name="manifestPrefix">The embedded resource manifest prefix.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition SetEmbeddedJson<TAssemblyMarker>(string manifestPrefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPrefix);
        EmbeddedJsonAssembly = typeof(TAssemblyMarker).Assembly;
        EmbeddedJsonPrefix = manifestPrefix;
        return this;
    }

    /// <summary>
    /// Returns the configured path or defaults to the last segment of <see cref="Name"/>,
    /// optionally combined with <paramref name="prefix"/>.
    /// </summary>
    /// <param name="prefix">An optional root directory prefix.</param>
    /// <returns>The resolved resource directory path.</returns>
    public string GetPathOrDefault(string? prefix = null)
    {
        var path = Path ?? Name.Split('.').Last();
        return prefix is not null ? System.IO.Path.Combine(prefix, path) : path;
    }

    /// <summary>
    /// Replaces the allowed resource store list with <paramref name="storesNames"/>.
    /// </summary>
    /// <param name="storesNames">The store names allowed to populate this resource.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition WithStores(List<string> storesNames)
    {
        ArgumentNullException.ThrowIfNull(storesNames);
        _stores.Clear();
        AddStore(storesNames.ToArray());
        return this;
    }

    /// <summary>
    /// Adds one or more store names to this resource's store allowlist.
    /// </summary>
    /// <param name="storesNames">The store names to add.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition AddStore(params string[] storesNames)
    {
        ArgumentNullException.ThrowIfNull(storesNames);
        foreach (var name in storesNames)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Store name cannot be empty", nameof(storesNames));
            }

            if (!_stores.Contains(name))
            {
                _stores.Add(name);
            }
        }

        return this;
    }

    /// <summary>
    /// Sets the relative directory path containing JSON localization files for this resource.
    /// </summary>
    /// <param name="path">The relative path.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition SetPath(string path)
    {
        Path = path;
        return this;
    }

    /// <summary>
    /// Removes one or more base resource names from this resource's inheritance list.
    /// </summary>
    /// <param name="resourceNames">The resource names to remove.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition RemoveExtend(params string[] resourceNames)
    {
        foreach (var name in resourceNames)
        {
            _extends.Remove(name);
        }

        return this;
    }

    /// <summary>
    /// Inherits localized strings from the specified base resource name.
    /// </summary>
    /// <param name="resourceName">The base resource name to extend.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition Extend(string resourceName)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
        {
            throw new ArgumentException("resource name cannot be null or empty", nameof(resourceName));
        }

        if (resourceName == Name)
        {
            throw new InvalidOperationException($"resource '{Name}' cannot extend itself");
        }

        if (!_extends.Contains(resourceName))
        {
            _extends.Add(resourceName);
        }

        return this;
    }

    /// <summary>
    /// Inherits localized strings from <typeparamref name="TResource"/>.
    /// </summary>
    /// <typeparam name="TResource">The base localization resource marker type.</typeparam>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition Extend<TResource>()
    {
        Extend(ResourceNameAttribute.GetName(typeof(TResource)));
        return this;
    }

    /// <summary>
    /// Inherits localized strings from one or more base resource marker types.
    /// </summary>
    /// <param name="resourceTypes">The base resource marker types to extend.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition Extend(params Type[] resourceTypes)
    {
        foreach (var resourceType in resourceTypes)
        {
            Extend(ResourceNameAttribute.GetName(resourceType));
        }

        return this;
    }

    /// <summary>
    /// Removes one or more base resource marker types from this resource's inheritance list.
    /// </summary>
    /// <param name="resourceTypes">The base resource marker types to remove.</param>
    /// <returns>This <see cref="ResourceDefinition"/> instance for chaining.</returns>
    public ResourceDefinition RemoveExtend(params Type[] resourceTypes)
    {
        foreach (var resourceType in resourceTypes)
        {
            _extends.Remove(ResourceNameAttribute.GetName(resourceType));
        }

        return this;
    }
}
