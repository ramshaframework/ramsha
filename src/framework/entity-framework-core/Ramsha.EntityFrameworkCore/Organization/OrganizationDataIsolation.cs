using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Options controlling EF Core company and branch data isolation filters and interceptors.
/// </summary>
public sealed class OrganizationDataOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether organization data isolation is active.
    /// </summary>
    public bool Enabled { get; set; }
}

/// <summary>
/// Extension methods for enabling organization data isolation in EF Core.
/// </summary>
public static class OrganizationDataServiceCollectionExtensions
{
    /// <summary>
    /// Explicit opt-in for company/branch filters and ownership stamping.
    /// OrganizationPersistenceModule also enables this. No schema is applied.
    /// </summary>
    public static IServiceCollection AddOrganizationDataIsolation(this IServiceCollection services)
    {
        services.Configure<OrganizationDataOptions>(o => o.Enabled = true);
        return services;
    }
}

/// <summary>
/// Built-in EF Core global query filter restricting <see cref="ICompanyOwned"/> entities to the current company.
/// </summary>
/// <typeparam name="TDbContext">The DbContext type.</typeparam>
public sealed class CompanyEFGlobalFilter<TDbContext> : EFGlobalQueryFilterProvider<TDbContext, ICompanyOwned>
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    /// <inheritdoc />
    protected override Expression<Func<ICompanyOwned, bool>> CreateFilterExpression(TDbContext db)
        => x => !db.OrganizationDataIsolationEnabled ||
            (db.CurrentOrganization.CompanyId != null && x.CompanyId == db.CurrentOrganization.CompanyId);
}

/// <summary>
/// Built-in EF Core global query filter restricting <see cref="IBranchOwned"/> entities to the current company and branch.
/// </summary>
/// <typeparam name="TDbContext">The DbContext type.</typeparam>
public sealed class BranchEFGlobalFilter<TDbContext> : EFGlobalQueryFilterProvider<TDbContext, IBranchOwned>
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    /// <inheritdoc />
    protected override Expression<Func<IBranchOwned, bool>> CreateFilterExpression(TDbContext db)
        => x => !db.OrganizationDataIsolationEnabled ||
            (db.CurrentOrganization.CompanyId != null &&
                (db.CurrentOrganization.BranchId == null || x.BranchId == db.CurrentOrganization.BranchId));
}

/// <summary>
/// <see cref="SaveChangesInterceptor"/> that stamps <see cref="ICompanyOwned.CompanyId"/> on added entities
/// and rejects cross-company modifications or deletions.
/// </summary>
public class CompanyOwnedInterceptor(ICurrentOrganization current, IOptions<OrganizationDataOptions> options) : SaveChangesInterceptor
{
    private void Apply(DbContext? db)
    {
        if (!options.Value.Enabled || db is null)
        {
            return;
        }

        foreach (var entry in db.ChangeTracker.Entries<ICompanyOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var company = current.RequireCompanyId();
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CompanyId ??= company;
            }

            if (entry.Entity.CompanyId != company ||
                (entry.State != EntityState.Added &&
                 !Equals(entry.Property(nameof(ICompanyOwned.CompanyId)).OriginalValue, company)))
            {
                throw new RamshaErrorException((RamshaResultStatus)403, "Cross-company ownership changes are not allowed.");
            }
        }
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result)
    {
        Apply(data.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData data,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Apply(data.Context);
        return ValueTask.FromResult(result);
    }
}

/// <summary>
/// <see cref="SaveChangesInterceptor"/> that stamps <see cref="IBranchOwned.BranchId"/> on added entities
/// and prevents cross-branch writes or branch ownership reassignment.
/// </summary>
public class BranchOwnedInterceptor(ICurrentOrganization current, IOptions<OrganizationDataOptions> options) : SaveChangesInterceptor
{
    private void Apply(DbContext? db)
    {
        if (!options.Value.Enabled || db is null)
        {
            return;
        }

        foreach (var entry in db.ChangeTracker.Entries<IBranchOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            if (entry.Entity is not ICompanyOwned)
            {
                throw new InvalidOperationException("Branch-owned entities must also implement ICompanyOwned.");
            }

            if (entry.State == EntityState.Added)
            {
                var branch = current.RequireBranchId();
                entry.Entity.BranchId ??= branch;
                if (entry.Entity.BranchId != branch)
                {
                    throw new RamshaErrorException((RamshaResultStatus)403, "Cross-branch writes are not allowed.");
                }
            }
            else
            {
                if (entry.Entity.BranchId is null ||
                    (current.BranchId is { } branch && entry.Entity.BranchId != branch) ||
                    entry.Property(nameof(IBranchOwned.BranchId)).IsModified)
                {
                    throw new RamshaErrorException((RamshaResultStatus)403, "Branch ownership cannot be reassigned.");
                }
            }
        }
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result)
    {
        Apply(data.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData data,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Apply(data.Context);
        return ValueTask.FromResult(result);
    }
}
