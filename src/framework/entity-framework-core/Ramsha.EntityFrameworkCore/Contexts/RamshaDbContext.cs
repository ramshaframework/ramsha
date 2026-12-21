using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Base EF Core <see cref="DbContext"/> for Ramsha modules providing global query filter application,
/// organization data-isolation concurrency tokens, lifecycle callbacks, and unit-of-work initialization.
/// </summary>
/// <typeparam name="TDbContext">The concrete derived DbContext type.</typeparam>
public abstract class RamshaEFDbContext<TDbContext>(DbContextOptions<TDbContext> dbContextOptions)
    : DbContext(dbContextOptions), IRamshaEFDbContext
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    /// <inheritdoc />
    [Injectable]
    public IServiceProvider ServiceProvider { get; set; } = default!;

    /// <summary>Gets the configured <see cref="RamshaDbContextOptions"/>.</summary>
    protected IOptions<RamshaDbContextOptions> Options => ServiceProvider.GetLazyRequiredService<IOptions<RamshaDbContextOptions>>().Value;

    /// <summary>Gets the active <see cref="IGlobalQueryFilterManager"/> controlling runtime filter states.</summary>
    protected IGlobalQueryFilterManager GlobalDataFilterManager => ServiceProvider.GetLazyRequiredService<IGlobalQueryFilterManager>().Value;

    /// <summary>Gets the <see cref="IUnitOfWorkManager"/> managing active units of work.</summary>
    protected IUnitOfWorkManager UnitOfWorkManager => ServiceProvider.GetLazyService<IUnitOfWorkManager>().Value;

    /// <summary>Gets the current organization context used by company and branch query filters.</summary>
    public ICurrentOrganization CurrentOrganization => ServiceProvider.GetRequiredService<ICurrentOrganization>();

    /// <summary>Gets a value indicating whether organization data isolation filters are enabled.</summary>
    public bool OrganizationDataIsolationEnabled => ServiceProvider.GetService<IOptions<OrganizationDataOptions>>()?.Value.Enabled == true;

    /// <summary>
    /// Returns <see langword="true"/> when the global query filter <typeparamref name="TFilter"/> is enabled.
    /// </summary>
    /// <typeparam name="TFilter">The filter marker interface type.</typeparam>
    public bool IsFilterEnabled<TFilter>()
        where TFilter : class
        => GlobalDataFilterManager.IsEnabled<TFilter>();

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Returns the built-in EF Core global query filter providers applied to every derived DbContext.
    /// </summary>
    protected virtual IEnumerable<IEFGlobalQueryFilterProvider<TDbContext>> GetBuiltInFilters()
    {
        yield return new SoftDeleteFilterProvider<TDbContext>();
        yield return new CompanyEFGlobalFilter<TDbContext>();
        yield return new BranchEFGlobalFilter<TDbContext>();
    }

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        Options.Value.DefaultOnConfiguringAction?.Invoke(this, optionsBuilder);
        foreach (var onConfiguringAction in Options.Value.OnConfiguringActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value ?? [])
        {
            ((Action<DbContext, DbContextOptionsBuilder>)onConfiguringAction).Invoke(this, optionsBuilder);
        }
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        var providers = ServiceProvider.GetService<IEnumerable<IEFGlobalQueryFilterProvider<TDbContext>>>();
        var filterApplier = ServiceProvider.GetRequiredService<EFGlobalQueryFilterApplier<TDbContext>>();

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var entityClrType = entityType.ClrType;
            var entityBuilder = modelBuilder.Entity(entityClrType);

            filterApplier.ApplyFilters(providers.Concat(GetBuiltInFilters()), entityClrType, entityBuilder, (TDbContext)this);
            // Include original ownership in UPDATE/DELETE predicates. Query filters alone
            // cannot protect detached/attached entities from cross-scope writes.
            if (typeof(ICompanyOwned).IsAssignableFrom(entityClrType))
            {
                entityBuilder.Property(nameof(ICompanyOwned.CompanyId)).IsConcurrencyToken();
            }

            if (typeof(IBranchOwned).IsAssignableFrom(entityClrType))
            {
                if (!typeof(ICompanyOwned).IsAssignableFrom(entityClrType))
                {
                    throw new InvalidOperationException("Branch-owned entities must also implement ICompanyOwned.");
                }

                entityBuilder.Property(nameof(IBranchOwned.BranchId)).IsConcurrencyToken();
            }
        }

        Options.Value.DefaultOnModelCreatingAction?.Invoke(this, modelBuilder);
        foreach (var onModelCreatingAction in Options.Value.OnModelCreatingActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value ?? [])
        {
            ((Action<DbContext, ModelBuilder>)onModelCreatingAction).Invoke(this, modelBuilder);
        }
    }

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        if (ServiceProvider == null || Options == null)
        {
            return;
        }

        Options.Value.DefaultConventionAction?.Invoke(this, configurationBuilder);
        foreach (var conventionAction in Options.Value.ConventionActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value ?? [])
        {
            ((Action<DbContext, ModelConfigurationBuilder>)conventionAction).Invoke(this, configurationBuilder);
        }
    }

    /// <inheritdoc />
    public virtual void Init(EfDbContextInitContext initContext)
    {
        if (initContext.UnitOfWork.Options.Timeout.HasValue &&
            Database.IsRelational() &&
            !Database.GetCommandTimeout().HasValue)
        {
            Database.SetCommandTimeout(TimeSpan.FromMilliseconds(initContext.UnitOfWork.Options.Timeout.Value));
        }

        ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
    }
}
