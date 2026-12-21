using Ramsha;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Helpers for queueing and executing pre-configuration option actions before service registration finishes.
/// </summary>
public static class ServiceCollectionPreConfigExtensions
{
    /// <summary>Queues an action to configure <typeparamref name="TOptions"/> during module preparation.</summary>
    public static IServiceCollection PrepareOptions<TOptions>(this IServiceCollection services, Action<TOptions> optionsAction)
    {
        services.GetPrepareConfigureActions<TOptions>().Add(optionsAction);
        return services;
    }

    /// <summary>Creates a new <typeparamref name="TOptions"/> instance and executes all queued prepare actions.</summary>
    public static TOptions ExecutePreparedOptions<TOptions>(this IServiceCollection services)
        where TOptions : new()
    {
        return services.ExecutePreparedOptions(new TOptions());
    }

    /// <summary>Executes all queued prepare actions against <paramref name="options"/>.</summary>
    public static TOptions ExecutePreparedOptions<TOptions>(this IServiceCollection services, TOptions options)
    {
        services.GetPrepareConfigureActions<TOptions>().Configure(options);
        return options;
    }

    /// <summary>Gets or registers the <see cref="PreConfigureActionList{TOptions}"/> singleton for <typeparamref name="TOptions"/>.</summary>
    public static PreConfigureActionList<TOptions> GetPrepareConfigureActions<TOptions>(this IServiceCollection services)
    {
        var actionList = services.GetSingletonInstanceOrNull<IObjectAccessor<PreConfigureActionList<TOptions>>>()?.Value;
        if (actionList == null)
        {
            actionList = new PreConfigureActionList<TOptions>();
            services.AddObjectAccessor(actionList);
        }

        return actionList;
    }
}
