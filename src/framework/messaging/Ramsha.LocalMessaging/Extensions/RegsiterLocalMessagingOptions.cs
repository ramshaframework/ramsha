using LiteBus.Events;
using LiteBus.Extensions.Microsoft.DependencyInjection;
using LiteBus.Queries;
using Ramsha.LocalMessaging;
using Ramsha.LocalMessaging.Abstractions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering Ramsha local messaging options with LiteBus.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Configures LiteBus command, query, and event modules from the provided <paramref name="options"/>.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="options">Options containing assemblies and explicit command handlers to register.</param>
    public static void RegisterLocalMessagingOptions(
        this IServiceCollection services,
        LocalMessagingOptions options)
    {
        var assemblies = options.Assemblies;
        services.AddLiteBus(builder =>
        {
            builder.AddRamshaCommandModule(module =>
            {
                foreach (var handler in options.CommandHandlers)
                {
                    module.Register(handler);
                }

                foreach (var assembly in assemblies)
                {
                    module.RegisterFromAssembly(assembly);
                }
            });

            builder.AddRamshaQueryModule(module =>
            {
                foreach (var assembly in assemblies)
                {
                    module.RegisterFromAssembly(assembly);
                }
            });

            builder.AddEventModule(module =>
            {
                foreach (var assembly in assemblies)
                {
                    module.RegisterFromAssembly(assembly);
                }
            });
        });
    }
}
