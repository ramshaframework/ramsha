using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;



public class ResourceDefinition
{
    public string Name { get; private set; }
    public string? Path { get; private set; }

    /// <summary>Whether this resource's texts are safe for client delivery. False unless explicitly opted in.</summary>
    public bool IsClient { get; private set; }

    /// <summary>Classify this resource at its owning module. Does not opt in its ancestors.</summary>
    public ResourceDefinition ExposeToClient(bool expose = true)
    {
        IsClient = expose;
        return this;
    }

    internal System.Reflection.Assembly? EmbeddedJsonAssembly { get; private set; }
    internal string? EmbeddedJsonPrefix { get; private set; }

    /// <summary>
    /// Loads culture JSON from the marker assembly before this resource's physical
    /// JSON files. Prefix is the manifest name without the culture/file suffix.
    /// </summary>
    public ResourceDefinition SetEmbeddedJson<TAssemblyMarker>(string manifestPrefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPrefix);
        EmbeddedJsonAssembly = typeof(TAssemblyMarker).Assembly;
        EmbeddedJsonPrefix = manifestPrefix;
        return this;
    }

    private readonly List<string> _stores = [];
    public IReadOnlyList<string> Stores => _stores.AsReadOnly();

    private readonly List<string> _extends = [];
    public IReadOnlyList<string> Extends => _extends.AsReadOnly();

    public string GetPathOrDefault(string? prefix = null)
    {
        var path = Path ?? Name.Split('.').Last();
        return prefix is not null ? System.IO.Path.Combine(prefix, path) : path;
    }

    public ResourceDefinition WithStores(List<string> storesNames)
    {
        ArgumentNullException.ThrowIfNull(storesNames);
        _stores.Clear();
        AddStore(storesNames.ToArray());
        return this;
    }

    public ResourceDefinition AddStore(params string[] storesNames)
    {
        ArgumentNullException.ThrowIfNull(storesNames);
        foreach (var name in storesNames)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Store name cannot be empty", nameof(storesNames));
            if (!_stores.Contains(name)) _stores.Add(name);
        }
        return this;
    }

    public ResourceDefinition SetPath(string path)
    {
        Path = path;
        return this;
    }

    public ResourceDefinition RemoveExtend(params string[] resourceNames)
    {
        foreach (var name in resourceNames)
        {
            _extends.Remove(name);
        }
        return this;
    }


    public ResourceDefinition Extend(string resourceName)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
            throw new ArgumentException("resource name cannot be null or empty", nameof(resourceName));

        if (resourceName == Name)
            throw new InvalidOperationException($"resource '{Name}' cannot extend itself");

        if (!_extends.Contains(resourceName))
        {
            _extends.Add(resourceName);
        }
        return this;
    }
    public ResourceDefinition Extend<TResource>()
    {
        Extend(ResourceNameAttribute.GetName(typeof(TResource)));
        return this;
    }

    public ResourceDefinition Extend(params Type[] resourceTypes)
    {
        foreach (var resourceType in resourceTypes)
        {
            Extend(ResourceNameAttribute.GetName(resourceType));
        }
        return this;
    }

    public ResourceDefinition RemoveExtend(params Type[] resourceTypes)
    {
        foreach (var resourceType in resourceTypes)
        {
            _extends.Remove(ResourceNameAttribute.GetName(resourceType));
        }
        return this;
    }


    internal ResourceDefinition(string name)
    {
        Name = name;
    }


}
