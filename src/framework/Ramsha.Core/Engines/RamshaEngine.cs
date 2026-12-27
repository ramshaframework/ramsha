using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// Base orchestrator for loading Ramsha modules, executing prepare/build phases, and running init/shutdown hooks.
/// </summary>
public abstract class RamshaEngine : IRamshaEngine
{
    /// <inheritdoc />
    public IReadOnlyList<IModuleDescriptor> Modules { get; protected set; } = Array.Empty<IModuleDescriptor>();

    /// <summary>Indicates whether <see cref="ConfigureAsync"/> has already completed.</summary>
    protected bool _configured;

    /// <summary>Service collection bound to this engine.</summary>
    protected readonly IServiceCollection _services;

    /// <inheritdoc />
    public IServiceProvider ServiceProvider { get; private set; } = default!;

    internal RamshaEngine(IServiceCollection services)
    {
        _services = services;
        services.AddSingleton<IRamshaEngine>(this);
        services.AddSingleton<IModuleContainer>(this);
        ConfigureCoreServices(_services);
    }

    /// <summary>Registers core framework services and object accessors.</summary>
    protected virtual void ConfigureCoreServices(IServiceCollection services)
    {
        services.AddRamshaCoreServices();
        services.AddObjectAccessor<IServiceProvider>();
    }

    /// <summary>Stores the built service provider and updates its object accessor.</summary>
    protected virtual void InternalSetServiceProvider(IServiceProvider serviceProvider)
    {
        ServiceProvider = serviceProvider;
        ServiceProvider.GetRequiredService<ObjectAccessor<IServiceProvider>>().Value = ServiceProvider;
    }

    /// <summary>Replays bootstrap logs and invokes registered initialization hooks.</summary>
    protected virtual async Task InitializeAsync()
    {
        using var scope = ServiceProvider.CreateScope();
        ReplayLogs(scope.ServiceProvider);
        await scope.ServiceProvider
            .GetRequiredService<IRamshaHooksManager>()
            .Initialize(new InitContext(scope.ServiceProvider));
    }

    /// <inheritdoc />
    public virtual async Task ShutdownAsync()
    {
        using var scope = ServiceProvider.CreateScope();
        await scope.ServiceProvider
            .GetRequiredService<IRamshaHooksManager>()
            .Shutdown(new ShutdownContext(scope.ServiceProvider));
    }

    /// <summary>Executes <see cref="IRamshaModule.BuildServicesAsync"/> for each module in dependency order.</summary>
    protected virtual async Task ConfigureModulesService(BuildServicesContext context, IReadOnlyList<IModuleDescriptor> modules)
    {
        foreach (var module in modules)
        {
            try
            {
                await module.Instance.BuildServicesAsync(context);
            }
            catch (Exception ex)
            {
                throw new Exception($"An error occurred during {nameof(IRamshaModule.BuildServicesAsync)} phase of the module {module.Type.AssemblyQualifiedName}. See the inner exception for details.", ex);
            }
        }
    }

    /// <summary>Executes <see cref="IRamshaModule.PrepareAsync"/> for each module in dependency order.</summary>
    protected virtual async Task PrepareModules(PrepareContext context, IReadOnlyList<IModuleDescriptor> modules)
    {
        foreach (var module in modules)
        {
            try
            {
                await module.Instance.PrepareAsync(context);
            }
            catch (Exception ex)
            {
                throw new Exception($"An error occurred during {nameof(IRamshaModule.Prepare)} phase of the module {module.Type.AssemblyQualifiedName}. See the inner exception for details.", ex);
            }
        }
    }

    /// <inheritdoc />
    public virtual async Task ConfigureAsync()
    {
        if (_configured)
        {
            throw new RamshaException("Ramsha has already configured before");
        }

        Modules = LoadModules(_services);
        RamshaAssemblyHelpers.LoadSolutionDlls();

        var prepareContext = _services.GetSingletonInstanceOrNull<PrepareContext>() ?? new PrepareContext(_services);
        if (!_services.IsAdded<PrepareContext>())
        {
            _services.AddSingleton(prepareContext);
        }

        await PrepareModules(prepareContext, Modules);

        var context = _services.GetSingletonInstanceOrNull<BuildServicesContext>() ?? new BuildServicesContext(_services);
        if (!_services.IsAdded<BuildServicesContext>())
        {
            _services.AddSingleton(context);
        }

        await ConfigureModulesService(context, Modules);

        _services.AddRamshaHooks();
        _configured = true;
    }

    /// <summary>Discovers and orders module descriptors for this engine.</summary>
    protected abstract IReadOnlyList<IModuleDescriptor> LoadModules(IServiceCollection services);

    /// <summary>Replays buffered bootstrap logs into the configured <see cref="ILogger{TCategoryName}"/>.</summary>
    protected virtual void ReplayLogs(IServiceProvider serviceProvider)
    {
        var logger = serviceProvider.GetService<ILogger<RamshaEngine>>();
        if (logger == null)
        {
            return;
        }

        var bootstrapLogger = serviceProvider.GetRequiredService<IBootstrapLoggerFactory>().Create<RamshaEngine>();
        bootstrapLogger.ReplayTo(logger);
        bootstrapLogger.ClearEntries();
    }
}
