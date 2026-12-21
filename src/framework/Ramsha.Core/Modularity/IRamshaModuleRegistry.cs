namespace Ramsha;

/// <summary>
/// Tracks registered module instances and dependency edges during discovery.
/// </summary>
public interface IRamshaModuleRegistry
{
    /// <summary>Records a module type and its singleton instance.</summary>
    void RegisterModule(Type moduleType, IRamshaModule instance);

    /// <summary>Records a dependency edge from <paramref name="moduleType"/> to <paramref name="dependsOn"/>.</summary>
    void AddDependency(Type moduleType, Type dependsOn);

    /// <summary>Returns the declared direct dependencies for <paramref name="moduleType"/>.</summary>
    IReadOnlyList<Type> GetDependencies(Type moduleType);

    /// <summary>Returns all registered module types.</summary>
    IReadOnlyList<Type> GetAllModules();

    /// <summary>Gets the registered instance for <paramref name="moduleType"/>.</summary>
    IRamshaModule GetInstance(Type moduleType);

    /// <summary>Returns <see langword="true"/> if <paramref name="moduleType"/> has already been registered.</summary>
    bool IsRegistered(Type moduleType);
}

/// <summary>
/// Default in-memory implementation of <see cref="IRamshaModuleRegistry"/>.
/// </summary>
public class RamshaModuleRegistry : IRamshaModuleRegistry
{
    private readonly Dictionary<Type, ModuleEntry> _modules = new();
    private readonly Dictionary<Type, HashSet<Type>> _dependencies = new();

    private sealed class ModuleEntry
    {
        public IRamshaModule Instance { get; set; } = null!;
    }

    /// <inheritdoc />
    public void RegisterModule(Type moduleType, IRamshaModule instance)
    {
        if (!_modules.ContainsKey(moduleType))
        {
            _modules[moduleType] = new ModuleEntry { Instance = instance };
            _dependencies[moduleType] = new HashSet<Type>();
        }
    }

    /// <inheritdoc />
    public void AddDependency(Type moduleType, Type dependsOn)
    {
        if (!_modules.ContainsKey(moduleType))
        {
            throw new InvalidOperationException($"Module {moduleType.Name} not registered");
        }

        _dependencies[moduleType].Add(dependsOn);
    }

    /// <inheritdoc />
    public IReadOnlyList<Type> GetDependencies(Type moduleType)
    {
        return _dependencies.TryGetValue(moduleType, out var deps)
            ? deps.ToList()
            : new List<Type>();
    }

    /// <inheritdoc />
    public IReadOnlyList<Type> GetAllModules() => _modules.Keys.ToList();

    /// <inheritdoc />
    public IRamshaModule GetInstance(Type moduleType) => _modules[moduleType].Instance;

    /// <inheritdoc />
    public bool IsRegistered(Type moduleType) => _modules.ContainsKey(moduleType);
}
