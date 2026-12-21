namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Wraps a delegate as an <see cref="IRamshaDbContextConfigurator"/> implementation.
/// </summary>
public class RamshaDbContextConfiguratorAction : IRamshaDbContextConfigurator
{
    /// <summary>Gets the configuration delegate to invoke.</summary>
    public Action<RamshaDbContextConfigurationContext> Action { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaDbContextConfiguratorAction"/>.
    /// </summary>
    /// <param name="action">The delegate configuring DbContext options.</param>
    public RamshaDbContextConfiguratorAction(Action<RamshaDbContextConfigurationContext> action)
    {
        Action = action;
    }

    /// <inheritdoc />
    public void Configure(RamshaDbContextConfigurationContext context)
    {
        Action.Invoke(context);
    }
}

/// <summary>
/// Strongly typed <see cref="RamshaDbContextConfiguratorAction"/> targeting <typeparamref name="TDbContext"/>.
/// </summary>
/// <typeparam name="TDbContext">The target DbContext type.</typeparam>
public class RamshaDbContextConfiguratorAction<TDbContext> : RamshaDbContextConfiguratorAction
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    /// <summary>
    /// Initializes a new instance of <see cref="RamshaDbContextConfiguratorAction{TDbContext}"/>.
    /// </summary>
    /// <param name="action">The delegate configuring DbContext options.</param>
    public RamshaDbContextConfiguratorAction(Action<RamshaDbContextConfigurationContext> action)
        : base(action)
    {
    }
}
