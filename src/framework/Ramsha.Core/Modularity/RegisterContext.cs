using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ramsha;

/// <summary>
/// Context passed to <see cref="IRamshaModule.Register"/> to declare dependencies on other modules.
/// </summary>
public class RegisterContext
{
    private readonly IRamshaModuleRegistry _registry;
    private readonly Type _currentModule;
    private readonly IServiceCollection _services;
    private readonly ILogger _logger;
    private readonly IConfiguration _configuration;
    private readonly ModuleRegistrationState _registrationState;

    /// <summary>Initializes a new instance of <see cref="RegisterContext"/>.</summary>
    public RegisterContext(
        IRamshaModuleRegistry registry,
        Type currentModule,
        IServiceCollection services,
        ILogger? logger = null,
        IConfiguration? configuration = null)
        : this(registry, currentModule, services, logger, configuration, new ModuleRegistrationState())
    {
    }

    internal RegisterContext(
        IRamshaModuleRegistry registry,
        Type currentModule,
        IServiceCollection services,
        ILogger? logger,
        IConfiguration? configuration,
        ModuleRegistrationState registrationState)
    {
        _registry = registry;
        _currentModule = currentModule;
        _services = services;
        _logger = logger ?? NullLogger.Instance;
        _configuration = configuration ?? services.GetConfiguration();
        _registrationState = registrationState;
    }

    /// <summary>Gets the application configuration.</summary>
    public IConfiguration Configuration => _configuration;

    /// <summary>Gets the bootstrap logger used during registration.</summary>
    public ILogger Logger => _logger;

    /// <summary>Declares a dependency on module <typeparamref name="TModule"/>.</summary>
    public RegisterContext DependsOn<TModule>() where TModule : IRamshaModule
    {
        return DependsOn(typeof(TModule));
    }

    /// <summary>Declares a dependency on <paramref name="moduleType"/> and registers it recursively if absent.</summary>
    public RegisterContext DependsOn(Type moduleType)
    {
        if (!typeof(IRamshaModule).IsAssignableFrom(moduleType))
        {
            throw new ArgumentException($"Type must implement {nameof(IRamshaModule)}", nameof(moduleType));
        }

        _logger?.LogDebug("Module {Module} depends on {Dependency}", _currentModule.Name, moduleType.Name);

        _registry.AddDependency(_currentModule, moduleType);

        if (!_registry.IsRegistered(moduleType))
        {
            _logger?.LogDebug("Auto-registering dependency module: {Module}", moduleType.Name);
            var instance = Activator.CreateInstance(moduleType) as IRamshaModule
                ?? throw new InvalidOperationException($"Cannot create instance of {moduleType.Name}");
            _registry.RegisterModule(moduleType, instance);
            _services.TryAdd(ServiceDescriptor.Singleton(moduleType, instance));
        }

        if (!_registrationState.IsComplete(moduleType) && !_registrationState.IsInProgress(moduleType))
        {
            RegisterModuleRecursive(moduleType);
        }

        return this;
    }

    private void RegisterModuleRecursive(Type moduleType)
    {
        var instance = _registry.GetInstance(moduleType);
        var dependencyContext = new RegisterContext(
            _registry,
            moduleType,
            _services,
            _logger,
            _configuration,
            _registrationState);
        dependencyContext.RegisterModule(instance);
    }

    internal void RegisterModule(IRamshaModule instance)
    {
        if (!_registrationState.TryBegin(_currentModule))
        {
            return;
        }

        try
        {
            instance.Register(this);
            _registrationState.Complete(_currentModule);
            _logger?.LogInformation("module: {Module} registered", _currentModule.Name);
        }
        finally
        {
            _registrationState.End(_currentModule);
        }
    }
}

internal sealed class ModuleRegistrationState
{
    private readonly HashSet<Type> _completed = [];
    private readonly HashSet<Type> _inProgress = [];

    internal bool IsComplete(Type type) => _completed.Contains(type);
    internal bool IsInProgress(Type type) => _inProgress.Contains(type);

    internal bool TryBegin(Type type)
        => !IsComplete(type) && _inProgress.Add(type);

    internal void Complete(Type type) => _completed.Add(type);
    internal void End(Type type) => _inProgress.Remove(type);
}
