namespace Ramsha;

/// <summary>
/// Ordered list of pre-configuration callbacks executed against an options instance.
/// </summary>
public class PreConfigureActionList<TOptions> : List<Action<TOptions>>
{
    /// <summary>Invokes every queued callback against <paramref name="options"/>.</summary>
    public void Configure(TOptions options)
    {
        foreach (var action in this)
        {
            action(options);
        }
    }

    /// <summary>Creates a default <typeparamref name="TOptions"/> instance and invokes every queued callback against it.</summary>
    public TOptions Configure()
    {
        var options = Activator.CreateInstance<TOptions>();
        Configure(options);
        return options;
    }
}
