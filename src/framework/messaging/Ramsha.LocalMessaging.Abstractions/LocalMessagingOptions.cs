using System.Reflection;

namespace Ramsha.LocalMessaging.Abstractions;

/// <summary>
/// Configuration options specifying which assemblies and command handlers are scanned by local messaging.
/// </summary>
public class LocalMessagingOptions
{
    private readonly List<Assembly> _assemblies = [];
    private readonly List<Type> _commandHandlers = [];

    /// <summary>
    /// Gets the assemblies scanned for commands, queries, events, and handlers.
    /// </summary>
    public IReadOnlyList<Assembly> Assemblies => _assemblies;

    /// <summary>
    /// Gets the explicitly registered command handler types.
    /// </summary>
    public IReadOnlyList<Type> CommandHandlers => _commandHandlers;

    /// <summary>
    /// Adds an explicit command handler type to be registered with the command module.
    /// </summary>
    /// <param name="type">The concrete command handler type.</param>
    public void AddCommandHandler(Type type)
    {
        _commandHandlers.Add(type);
    }

    /// <summary>
    /// Registers an assembly to be scanned for messages and handlers, ignoring duplicates by full name.
    /// </summary>
    /// <param name="assembly">The assembly to scan.</param>
    /// <returns>The same <see cref="LocalMessagingOptions"/> instance for chaining.</returns>
    public LocalMessagingOptions AddMessagesFromAssembly(Assembly assembly)
    {
        if (!_assemblies.Any(x => x.FullName == assembly.FullName))
        {
            _assemblies.Add(assembly);
        }

        return this;
    }

    /// <summary>
    /// Registers the assembly containing <typeparamref name="TAssemblyMarker"/> for message and handler scanning.
    /// </summary>
    /// <typeparam name="TAssemblyMarker">Any type located in the target assembly.</typeparam>
    /// <returns>The same <see cref="LocalMessagingOptions"/> instance for chaining.</returns>
    public LocalMessagingOptions AddMessagesFromAssembly<TAssemblyMarker>()
    {
        AddMessagesFromAssembly(typeof(TAssemblyMarker).Assembly);
        return this;
    }
}
