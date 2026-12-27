using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Loads and topologically sorts one or more starter modules for host-integrated Ramsha setups.
/// </summary>
public class RamshaAsServiceModuleLoader
{
    /// <summary>Loads modules starting from <paramref name="starterModuleTypes"/>.</summary>
    public IModuleDescriptor[] LoadModules(
        IServiceCollection services,
        Type[] starterModuleTypes,
        ILogger logger)
    {
        return LoadModules(services, starterModuleTypes, logger, new RamshaModuleRegistry(), new ModuleRegistrationState());
    }

    /// <summary>Loads modules starting from existing <paramref name="starterModuleInstances"/>.</summary>
    public IModuleDescriptor[] LoadModules(
        IServiceCollection services,
        IRamshaModule[] starterModuleInstances,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(starterModuleInstances);
        return LoadModules(services, starterModuleInstances.Select(instance =>
        {
            ArgumentNullException.ThrowIfNull(instance);
            return (instance.GetType(), (IRamshaModule?)instance);
        }), logger, new RamshaModuleRegistry(), new ModuleRegistrationState());
    }

    internal IModuleDescriptor[] LoadModules(
        IServiceCollection services,
        Type[] starterModuleTypes,
        ILogger logger,
        IRamshaModuleRegistry registry,
        ModuleRegistrationState registrationState)
    {
        ArgumentNullException.ThrowIfNull(starterModuleTypes);
        return LoadModules(services, starterModuleTypes.Select(type => (type, (IRamshaModule?)null)), logger, registry, registrationState);
    }

    private IModuleDescriptor[] LoadModules(
        IServiceCollection services,
        IEnumerable<(Type Type, IRamshaModule? Instance)> starters,
        ILogger logger,
        IRamshaModuleRegistry registry,
        ModuleRegistrationState registrationState)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(logger);
        var starterTypes = new List<Type>();

        // Seed every root before visiting any of them: a root may also be a
        // dependency of another root, and must retain one instance and registration.
        foreach (var (type, instance) in starters)
        {
            ArgumentNullException.ThrowIfNull(type);
            if (!typeof(IRamshaModule).IsAssignableFrom(type))
            {
                throw new ArgumentException($"Type must implement {nameof(IRamshaModule)}", nameof(type));
            }

            if (!registry.IsRegistered(type))
            {
                var module = instance ?? (Activator.CreateInstance(type) as IRamshaModule)
                    ?? throw new InvalidOperationException($"Cannot create instance of {type.Name}");
                registry.RegisterModule(type, module);
            }

            services.TryAdd(ServiceDescriptor.Singleton(type, registry.GetInstance(type)));
            if (!registrationState.IsComplete(type) && !starterTypes.Contains(type))
            {
                starterTypes.Add(type);
            }
        }

        logger.LogInformation("Registering {Count} starter modules", starterTypes.Count);
        foreach (var type in starterTypes)
        {
            // DependsOn recursively registers each dependency exactly once.
            var module = registry.GetInstance(type);
            new RegisterContext(registry, type, services, logger, null, registrationState).RegisterModule(module);
        }

        var descriptors = BuildDescriptorGraph(registry, logger);
        var sortedDescriptors = SortModulesByDependency(descriptors);

        logger.LogInformation("Loaded {TotalCount} modules from {StarterCount} starters", sortedDescriptors.Count, starterTypes.Count);
        ModuleLogHelper.LogModuleDiagram(logger, sortedDescriptors);
        return sortedDescriptors.ToArray();
    }

    private Dictionary<Type, ModuleDescriptor> BuildDescriptorGraph(
        IRamshaModuleRegistry registry,
        ILogger logger)
    {
        var descriptors = new Dictionary<Type, ModuleDescriptor>();

        foreach (var moduleType in registry.GetAllModules())
        {
            var instance = registry.GetInstance(moduleType);
            descriptors[moduleType] = new ModuleDescriptor(moduleType, instance);
        }

        foreach (var moduleType in registry.GetAllModules())
        {
            var descriptor = descriptors[moduleType];
            var dependencies = registry.GetDependencies(moduleType);

            foreach (var depType in dependencies)
            {
                if (descriptors.TryGetValue(depType, out var depDescriptor))
                {
                    descriptor.AddDependency(depDescriptor);
                }
                else
                {
                    logger.LogWarning(
                        "Dependency {Dependency} of module {Module} not found in registry",
                        depType.Name,
                        moduleType.Name);
                }
            }
        }

        return descriptors;
    }

    private List<IModuleDescriptor> SortModulesByDependency(
        Dictionary<Type, ModuleDescriptor> descriptors)
    {
        var visited = new HashSet<Type>();
        var tempMark = new HashSet<Type>();
        var result = new List<IModuleDescriptor>();
        var cycleDetected = false;
        Type? cycleStart = null;

        void Visit(Type moduleType)
        {
            if (tempMark.Contains(moduleType))
            {
                cycleDetected = true;
                cycleStart = moduleType;
                return;
            }

            if (visited.Contains(moduleType))
            {
                return;
            }

            tempMark.Add(moduleType);

            if (descriptors.TryGetValue(moduleType, out var descriptor))
            {
                foreach (var dep in descriptor.Dependencies)
                {
                    Visit(dep.Type);
                    if (cycleDetected)
                    {
                        return;
                    }
                }
            }

            tempMark.Remove(moduleType);
            visited.Add(moduleType);

            if (descriptors.TryGetValue(moduleType, out var desc))
            {
                result.Add(desc);
            }
        }

        foreach (var moduleType in descriptors.Keys)
        {
            if (!visited.Contains(moduleType))
            {
                Visit(moduleType);
                if (cycleDetected)
                {
                    throw new InvalidOperationException(
                        $"Circular dependency detected involving module {cycleStart?.Name} " +
                        $"Module dependency graph: {string.Join(" -> ", tempMark.Select(t => t.Name))}");
                }
            }
        }

        return result;
    }
}
