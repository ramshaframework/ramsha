using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Discovers, instantiates, and topologically sorts Ramsha modules.
/// </summary>
public interface IModuleLoader
{
    /// <summary>Loads modules starting from <paramref name="startupModuleType"/>.</summary>
    IModuleDescriptor[] LoadModules(IServiceCollection services, Type startupModuleType, ILogger logger);

    /// <summary>Loads modules starting from an existing <paramref name="startupModuleInstance"/>.</summary>
    IModuleDescriptor[] LoadModules(IServiceCollection services, IRamshaModule startupModuleInstance, ILogger logger);
}
