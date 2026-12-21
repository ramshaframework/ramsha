namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Configures EF Core options for any Ramsha DbContext.
/// </summary>
public interface IRamshaDbContextConfigurator
{
    /// <summary>
    /// Applies provider and option configuration to <paramref name="context"/>.
    /// </summary>
    void Configure(RamshaDbContextConfigurationContext context);
}

/// <summary>
/// Configures EF Core options for a specific <typeparamref name="TDbContext"/>.
/// </summary>
/// <typeparam name="TDbContext">The target DbContext type.</typeparam>
public interface IRamshaDbContextConfigurator<TDbContext>
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    /// <summary>
    /// Applies provider and option configuration to <paramref name="context"/>.
    /// </summary>
    void Configure(RamshaDbContextConfigurationContext<TDbContext> context);
}
