using System.Reflection;
using Ramsha;
using Ramsha.Security.Claims;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for discovering and registering Ramsha security components.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Scans Ramsha-accessible assemblies and registers all concrete
    /// <see cref="IRamshaClaimsPrincipalTransformer"/> implementations as transient services.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <see cref="IServiceCollection"/> instance for chaining.</returns>
    public static IServiceCollection AutoRegisterPrincipalTransformers(this IServiceCollection services)
    {
        var assemblies = RamshaAssemblyHelpers.GetAssembliesWithAccessToRamsha();
        var modifierTypes = assemblies
            .SelectMany(a =>
            {
                try
                {
                    return a.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    return ex.Types.Where(t => t != null)!;
                }
            })
            .Where(t => typeof(IRamshaClaimsPrincipalTransformer).IsAssignableFrom(t!)
                && t!.IsClass
                && !t.IsAbstract)
            .ToList()!;

        foreach (var type in modifierTypes)
        {
            services.AddTransient(type);
        }

        return services;
    }
}
