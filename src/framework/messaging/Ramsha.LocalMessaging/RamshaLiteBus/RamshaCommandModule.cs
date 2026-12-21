using LiteBus.Commands;
using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;
using LiteBus.Messaging.Registry;
using LiteBus.Runtime.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.LocalMessaging;

/// <summary>
/// LiteBus command module that registers newly discovered non-generic handlers
/// with Ramsha property injection support.
/// </summary>
public sealed class RamshaCommandModule : IModule
{
    private readonly Action<CommandModuleBuilder> _builder;

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaCommandModule"/>.
    /// </summary>
    /// <param name="builder">Callback used to register command handlers.</param>
    public RamshaCommandModule(Action<CommandModuleBuilder> builder)
    {
        _builder = builder ?? throw new ArgumentNullException(nameof(builder));
    }

    /// <inheritdoc />
    public void Build(IModuleConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var messageRegistry = MessageRegistryAccessor.Instance;
        var startIndex = messageRegistry.Handlers.Count;

        var moduleBuilder = new CommandModuleBuilder(messageRegistry);
        _builder(moduleBuilder);

        RegisterCommandServices(configuration);
        RegisterNewHandlers(configuration, messageRegistry, startIndex);
    }

    private static void RegisterCommandServices(IModuleConfiguration configuration)
    {
        configuration.DependencyRegistry.Register(new DependencyDescriptor(
            typeof(ICommandMediator),
            typeof(CommandMediator)));
    }

    private static void RegisterNewHandlers(
        IModuleConfiguration configuration,
        IMessageRegistry messageRegistry,
        int startIndex)
    {
        var newHandlers = messageRegistry.Handlers.Skip(startIndex);

        foreach (var handlerDescriptor in newHandlers)
        {
            var handlerType = handlerDescriptor.HandlerType;

            if (handlerType is { IsClass: true, IsAbstract: false })
            {
                if (handlerType.IsGenericType)
                {
                    configuration.DependencyRegistry.Register(new DependencyDescriptor(
                        handlerType,
                        handlerType));
                }
                else
                {
                    configuration.DependencyRegistry.Register(new DependencyDescriptor(
                        handlerType,
                        sp => sp.CreateInstanceWithPropInjection(handlerType)));
                }
            }
        }
    }
}
