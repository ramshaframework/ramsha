using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Entry point factory for creating and configuring Ramsha application engines.
/// </summary>
public static class RamshaFactory
{
    /// <summary>Creates and configures an internal Ramsha application engine rooted at <typeparamref name="TStartupModule"/>.</summary>
    public static IInternalRamshaAppEngine CreateApp<TStartupModule>(
        Action<AppCreationOptions>? optionsAction = null)
        where TStartupModule : IRamshaModule
    {
        return CreateApp(typeof(TStartupModule), optionsAction);
    }

    /// <summary>Creates and configures an internal Ramsha application engine rooted at <paramref name="startupModuleType"/>.</summary>
    public static IInternalRamshaAppEngine CreateApp(
        [NotNull] Type startupModuleType,
        Action<AppCreationOptions>? optionsAction = null)
    {
        var app = new InternalRamshaAppEngine(startupModuleType, optionsAction);
        Task.Run(() => app.ConfigureAsync()).GetAwaiter().GetResult();
        return app;
    }

    /// <summary>Asynchronously creates and configures an internal Ramsha application engine rooted at <typeparamref name="TStartupModule"/>.</summary>
    public static async Task<IInternalRamshaAppEngine> CreateAppAsync<TStartupModule>(
        Action<AppCreationOptions>? optionsAction = null)
        where TStartupModule : IRamshaModule
    {
        var app = CreateApp(typeof(TStartupModule), optionsAction);
        await app.ConfigureAsync();
        return app;
    }

    /// <summary>Asynchronously creates and configures an internal Ramsha application engine rooted at <paramref name="startupModuleType"/>.</summary>
    public static async Task<IInternalRamshaAppEngine> CreateAppAsync(
        [NotNull] Type startupModuleType,
        Action<AppCreationOptions>? optionsAction = null)
    {
        var app = new InternalRamshaAppEngine(startupModuleType, optionsAction);
        await app.ConfigureAsync();
        return app;
    }

    /// <summary>Asynchronously creates and configures an external Ramsha application engine attached to <paramref name="services"/>.</summary>
    public static async Task<IExternalRamshaAppEngine> CreateAppAsync<TStartupModule>(
        [NotNull] IServiceCollection services,
        Action<AppCreationOptions>? optionsAction = null)
        where TStartupModule : IRamshaModule
    {
        return await CreateAppAsync(typeof(TStartupModule), services, optionsAction);
    }

    /// <summary>Asynchronously creates and configures an external Ramsha application engine attached to <paramref name="services"/>.</summary>
    public static async Task<IExternalRamshaAppEngine> CreateAppAsync(
        [NotNull] Type startupModuleType,
        [NotNull] IServiceCollection services,
        Action<AppCreationOptions>? optionsAction = null)
    {
        var app = new ExternalRamshaAppEngine(startupModuleType, services, optionsAction);
        await app.ConfigureAsync();
        return app;
    }

    /// <summary>Creates and configures an external Ramsha application engine attached to <paramref name="services"/>.</summary>
    public static IExternalRamshaAppEngine CreateApp<TStartupModule>(
        [NotNull] IServiceCollection services,
        Action<AppCreationOptions>? optionsAction = null)
        where TStartupModule : IRamshaModule
    {
        return CreateApp(typeof(TStartupModule), services, optionsAction);
    }

    /// <summary>Creates and configures an external Ramsha application engine attached to <paramref name="services"/>.</summary>
    public static IExternalRamshaAppEngine CreateApp(
        Type startupModuleType,
        [NotNull] IServiceCollection services,
        Action<AppCreationOptions>? optionsAction = null)
    {
        var app = new ExternalRamshaAppEngine(startupModuleType, services, options =>
        {
            optionsAction?.Invoke(options);
        });
        Task.Run(() => app.ConfigureAsync()).GetAwaiter().GetResult();
        return app;
    }
}
