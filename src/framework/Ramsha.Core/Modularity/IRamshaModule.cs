namespace Ramsha;

/// <summary>
/// Defines the lifecycle hooks implemented by every Ramsha module.
/// </summary>
public interface IRamshaModule
{
    /// <summary>Declares module dependencies using <paramref name="context"/>.</summary>
    void Register(RegisterContext context);

    /// <summary>Configures pre-build options before services are registered.</summary>
    void Prepare(PrepareContext context);

    /// <summary>Asynchronously configures pre-build options before services are registered.</summary>
    Task PrepareAsync(PrepareContext context);

    /// <summary>Asynchronously registers services into DI.</summary>
    Task BuildServicesAsync(BuildServicesContext context);

    /// <summary>Synchronously registers services into DI.</summary>
    void BuildServices(BuildServicesContext context);
}

/// <summary>
/// Convenience base class providing no-op defaults for <see cref="IRamshaModule"/> lifecycle methods.
/// </summary>
public abstract class RamshaModule : IRamshaModule
{
    /// <inheritdoc />
    public virtual void BuildServices(BuildServicesContext context)
    {
    }

    /// <inheritdoc />
    public virtual Task BuildServicesAsync(BuildServicesContext context)
    {
        BuildServices(context);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public virtual void Register(RegisterContext context)
    {
    }

    /// <inheritdoc />
    public virtual void Prepare(PrepareContext context)
    {
    }

    /// <inheritdoc />
    public virtual Task PrepareAsync(PrepareContext context)
    {
        Prepare(context);
        return Task.CompletedTask;
    }
}
