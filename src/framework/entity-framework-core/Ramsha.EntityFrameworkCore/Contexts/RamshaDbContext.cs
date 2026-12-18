
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

public abstract class RamshaEFDbContext<TDbContext>(DbContextOptions<TDbContext> dbContextOptions)
: DbContext(dbContextOptions), IRamshaEFDbContext
where TDbContext : RamshaEFDbContext<TDbContext>
{
    [Injectable]
    public IServiceProvider ServiceProvider { get; set; } = default!;
    protected IOptions<RamshaDbContextOptions> Options => ServiceProvider.GetLazyRequiredService<IOptions<RamshaDbContextOptions>>().Value;
    protected IGlobalQueryFilterManager GlobalDataFilterManager => ServiceProvider.GetLazyRequiredService<IGlobalQueryFilterManager>().Value;
    protected IUnitOfWorkManager UnitOfWorkManager => ServiceProvider.GetLazyService<IUnitOfWorkManager>().Value;

    public ICurrentOrganization CurrentOrganization => ServiceProvider.GetRequiredService<ICurrentOrganization>();
    public bool OrganizationDataIsolationEnabled => ServiceProvider.GetService<IOptions<OrganizationDataOptions>>()?.Value.Enabled == true;

    public bool IsFilterEnabled<TFilter>()
    where TFilter : class
    => GlobalDataFilterManager.IsEnabled<TFilter>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return base.SaveChangesAsync(cancellationToken);
    }

    protected virtual IEnumerable<IEFGlobalQueryFilterProvider<TDbContext>> GetBuiltInFilters()
    {
        yield return new SoftDeleteFilterProvider<TDbContext>();
        yield return new CompanyEFGlobalFilter<TDbContext>();
        yield return new BranchEFGlobalFilter<TDbContext>();
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        Options.Value.DefaultOnConfiguringAction?.Invoke(this, optionsBuilder);
        foreach (var onConfiguringAction in Options.Value.OnConfiguringActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value ?? [])
        {
            ((Action<DbContext, DbContextOptionsBuilder>)onConfiguringAction).Invoke(this, optionsBuilder);
        }
    }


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
                entityBuilder.Property(nameof(ICompanyOwned.CompanyId)).IsConcurrencyToken();
            if (typeof(IBranchOwned).IsAssignableFrom(entityClrType))
            {
                if (!typeof(ICompanyOwned).IsAssignableFrom(entityClrType))
                    throw new InvalidOperationException("Branch-owned entities must also implement ICompanyOwned.");
                entityBuilder.Property(nameof(IBranchOwned.BranchId)).IsConcurrencyToken();
            }

        }

        Options.Value.DefaultOnModelCreatingAction?.Invoke(this, modelBuilder);
        foreach (var onModelCreatingAction in Options.Value.OnModelCreatingActions.FirstOrDefault(x => x.Key == typeof(TDbContext)).Value ?? [])
        {
            ((Action<DbContext, ModelBuilder>)onModelCreatingAction).Invoke(this, modelBuilder);
        }
    }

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


