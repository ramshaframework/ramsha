using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Engine that integrates one or more Ramsha starter modules into an existing ASP.NET Core / Generic Host service collection.
/// </summary>
public class RamshaAsServiceEngine : RamshaEngine, IExternalRamshaEngine
{
    /// <summary>Gets or sets the starter module types to load; repeated host registrations are combined.</summary>
    public IEnumerable<Type> StarterModulesTypes;

    private readonly HashSet<Type> _preparedModules = [];
    private readonly HashSet<Type> _configuredModules = [];
    private readonly RamshaModuleRegistry _registry = new();
    private readonly ModuleRegistrationState _registrationState = new();
    private readonly RamshaAsServiceModuleLoader _loader = new();
    private readonly List<Action<PrepareContext>> _prepareActions = [];
    private readonly SemaphoreSlim _registrationLock = new(1, 1);
    private int _appliedPrepareActions;
    private bool _hooksPending;

    /// <summary>Initializes a new instance of <see cref="RamshaAsServiceEngine"/>.</summary>
    public RamshaAsServiceEngine(
        IServiceCollection services,
        IEnumerable<Type> starterModulesTypes,
        List<Action<PrepareContext>>? prepareActions = null)
        : base(services)
    {
        ArgumentNullException.ThrowIfNull(starterModulesTypes);
        StarterModulesTypes = starterModulesTypes.Distinct().ToList();
        if (prepareActions is not null)
        {
            _prepareActions.AddRange(prepareActions);
        }

        services.AddSingleton(this);
        services.AddSingleton<IExternalRamshaEngine>(this);
    }

    internal async Task ConfigureRegistrationAsync(
        IEnumerable<Type> starterModules,
        IEnumerable<Action<PrepareContext>> prepareActions)
    {
        await _registrationLock.WaitAsync();
        try
        {
            await ConfigureRegistrationCoreAsync(starterModules, prepareActions);
        }
        finally
        {
            _registrationLock.Release();
        }
    }

    private async Task ConfigureRegistrationCoreAsync(
        IEnumerable<Type> starterModules,
        IEnumerable<Action<PrepareContext>> prepareActions)
    {
        var starters = StarterModulesTypes as List<Type> ?? StarterModulesTypes.ToList();
        StarterModulesTypes = starters;
        var newModules = false;
        foreach (var type in starterModules)
        {
            if (!starters.Contains(type))
            {
                starters.Add(type);
                newModules = true;
            }
        }

        newModules |= starters.Any(type => !_registrationState.IsComplete(type) ||
            _configured && Modules.All(module => module.Type != type));
        var previousActions = _prepareActions.Count;
        _prepareActions.AddRange(prepareActions);
        var newActions = _prepareActions.Count != previousActions;

        if (!_configured)
        {
            await ConfigureAsync();
            return;
        }

        _hooksPending |= newModules;
        if (!newModules && !newActions && !_hooksPending && _appliedPrepareActions == _prepareActions.Count && Modules.All(module =>
                _preparedModules.Contains(module.Type) && _configuredModules.Contains(module.Type)))
        {
            return;
        }

        // The service collection and bootstrap contexts are shared across host
        // registrations. Only new modules and actions should execute again.
        if (newModules)
        {
            Modules = LoadModules(_services);
            RamshaAssemblyHelpers.LoadSolutionDlls();
        }

        var prepareContext = _services.GetSingletonInstance<PrepareContext>();
        await PrepareModules(prepareContext, Modules);
        var buildContext = _services.GetSingletonInstance<BuildServicesContext>();
        await ConfigureModulesService(buildContext, Modules);
        if (_hooksPending)
        {
            _services.AddRamshaHooks();
            _hooksPending = false;
        }
    }

    /// <inheritdoc />
    protected override async Task PrepareModules(PrepareContext context, IReadOnlyList<IModuleDescriptor> modules)
    {
        foreach (var module in modules.Where(module => !_preparedModules.Contains(module.Type)))
        {
            await base.PrepareModules(context, [module]);
            _preparedModules.Add(module.Type);
        }

        while (_appliedPrepareActions < _prepareActions.Count)
        {
            _prepareActions[_appliedPrepareActions](context);
            _appliedPrepareActions++;
        }
    }

    /// <inheritdoc />
    protected override async Task ConfigureModulesService(BuildServicesContext context, IReadOnlyList<IModuleDescriptor> modules)
    {
        foreach (var module in modules.Where(module => !_configuredModules.Contains(module.Type)))
        {
            await base.ConfigureModulesService(context, [module]);
            _configuredModules.Add(module.Type);
        }
    }

    /// <inheritdoc />
    protected override IReadOnlyList<IModuleDescriptor> LoadModules(IServiceCollection services)
    {
        var logger = services.GetBootstrapLogger<RamshaEngine>();
        return _loader.LoadModules(services, StarterModulesTypes.ToArray(), logger, _registry, _registrationState);
    }

    /// <inheritdoc />
    public async Task Initialize(IServiceProvider serviceProvider)
    {
        InternalSetServiceProvider(serviceProvider);
        await base.InitializeAsync();
    }

    /// <inheritdoc />
    public void SetServiceProvider(IServiceProvider serviceProvider)
    {
        if (ServiceProvider != null)
        {
            if (ServiceProvider != serviceProvider)
            {
                throw new Exception("Service provider was already set before to another service provider instance.");
            }

            return;
        }

        InternalSetServiceProvider(serviceProvider);
    }
}
