namespace Ramsha;

/// <summary>
/// Fluent builder for registering Ramsha modules and pre-configuration actions into an existing host.
/// </summary>
public class RamshaBuilder
{
    internal List<Type> Modules { get; } = new();
    internal List<Action<PrepareContext>> PrepareActions { get; } = new();

    /// <summary>Adds starter module <typeparamref name="T"/> if not already queued.</summary>
    public RamshaBuilder AddModule<T>() where T : IRamshaModule
    {
        var moduleType = typeof(T);
        if (!Modules.Any(x => x == moduleType))
        {
            Modules.Add(moduleType);
        }

        return this;
    }

    /// <summary>Queues a pre-configuration action to run against <typeparamref name="TOptions"/> during module preparation.</summary>
    public RamshaBuilder PrepareOptions<TOptions>(Action<TOptions> optionsAction)
        where TOptions : class
    {
        PrepareActions.Add(ctx => ctx.PrepareOptions(optionsAction));
        return this;
    }
}
