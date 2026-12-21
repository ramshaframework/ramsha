using LiteBus.Commands;
using LiteBus.Messaging;
using LiteBus.Queries;
using LiteBus.Runtime.Abstractions;

namespace Ramsha.LocalMessaging;

/// <summary>
/// Extension methods for registering Ramsha-customized LiteBus command and query modules.
/// </summary>
public static class RamshaModulesRegistryExtensions
{
    /// <summary>
    /// Ensures <see cref="MessageModule"/> is registered and adds <see cref="RamshaQueryModule"/>.
    /// </summary>
    /// <param name="moduleRegistry">The LiteBus module registry.</param>
    /// <param name="builderAction">Callback used to register query handlers.</param>
    /// <returns>The same <see cref="IModuleRegistry"/> instance for chaining.</returns>
    public static IModuleRegistry AddRamshaQueryModule(
        this IModuleRegistry moduleRegistry,
        Action<QueryModuleBuilder> builderAction)
    {
        ArgumentNullException.ThrowIfNull(moduleRegistry);
        ArgumentNullException.ThrowIfNull(builderAction);

        if (!moduleRegistry.IsModuleRegistered<MessageModule>())
        {
            moduleRegistry.Register(new MessageModule(_ => { }));
        }

        moduleRegistry.Register(new RamshaQueryModule(builderAction));
        return moduleRegistry;
    }

    /// <summary>
    /// Ensures <see cref="MessageModule"/> is registered and adds <see cref="RamshaCommandModule"/>.
    /// </summary>
    /// <param name="moduleRegistry">The LiteBus module registry.</param>
    /// <param name="builderAction">Callback used to register command handlers.</param>
    /// <returns>The same <see cref="IModuleRegistry"/> instance for chaining.</returns>
    public static IModuleRegistry AddRamshaCommandModule(
        this IModuleRegistry moduleRegistry,
        Action<CommandModuleBuilder> builderAction)
    {
        ArgumentNullException.ThrowIfNull(moduleRegistry);
        ArgumentNullException.ThrowIfNull(builderAction);

        if (!moduleRegistry.IsModuleRegistered<MessageModule>())
        {
            moduleRegistry.Register(new MessageModule(_ => { }));
        }

        moduleRegistry.Register(new RamshaCommandModule(builderAction));
        return moduleRegistry;
    }
}
