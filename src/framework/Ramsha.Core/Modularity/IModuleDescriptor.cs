using System.Reflection;

namespace Ramsha;

/// <summary>
/// Describes a loaded module instance, its assembly, and its direct dependencies.
/// </summary>
public interface IModuleDescriptor
{
    /// <summary>Gets the module CLR type.</summary>
    Type Type { get; }

    /// <summary>Gets the assembly declaring the module.</summary>
    Assembly Assembly { get; }

    /// <summary>Gets the singleton module instance.</summary>
    IRamshaModule Instance { get; }

    /// <summary>Gets the direct module dependencies.</summary>
    IReadOnlyList<IModuleDescriptor> Dependencies { get; }
}

/// <summary>
/// Default implementation of <see cref="IModuleDescriptor"/>.
/// </summary>
public class ModuleDescriptor : IModuleDescriptor
{
    private readonly List<IModuleDescriptor> _dependencies;

    /// <summary>Initializes a new instance of <see cref="ModuleDescriptor"/>.</summary>
    public ModuleDescriptor(Type moduleType, IRamshaModule instance)
    {
        Type = moduleType;
        Instance = instance;
        Assembly = moduleType.Assembly;
        _dependencies = [];
    }

    /// <summary>Adds a direct dependency descriptor if not already recorded.</summary>
    public void AddDependency(IModuleDescriptor descriptor)
    {
        if (!_dependencies.Any(x => x.Type == descriptor.Type))
        {
            _dependencies.Add(descriptor);
        }
    }

    /// <inheritdoc />
    public Type Type { get; }

    /// <inheritdoc />
    public Assembly Assembly { get; }

    /// <inheritdoc />
    public IRamshaModule Instance { get; }

    /// <inheritdoc />
    public IReadOnlyList<IModuleDescriptor> Dependencies => [.. _dependencies];
}
