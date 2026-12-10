using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

public sealed class OrganizationDataOptions
{
    public bool Enabled { get; set; }
}

public static class OrganizationDataServiceCollectionExtensions
{
    /// <summary>Explicit opt-in for company/branch filters and ownership stamping.
    /// OrganizationPersistenceModule also enables this. No schema is applied.</summary>
    public static IServiceCollection AddOrganizationDataIsolation(this IServiceCollection services)
    {
        services.Configure<OrganizationDataOptions>(o => o.Enabled = true);
        return services;
    }
}

public sealed class CompanyEFGlobalFilter<TDbContext> : EFGlobalQueryFilterProvider<TDbContext, ICompanyOwned>
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    protected override Expression<Func<ICompanyOwned, bool>> CreateFilterExpression(TDbContext db)
        => x => !db.OrganizationDataIsolationEnabled ||
            (db.CurrentOrganization.CompanyId != null && x.CompanyId == db.CurrentOrganization.CompanyId);
}

public sealed class BranchEFGlobalFilter<TDbContext> : EFGlobalQueryFilterProvider<TDbContext, IBranchOwned>
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    protected override Expression<Func<IBranchOwned, bool>> CreateFilterExpression(TDbContext db)
        => x => !db.OrganizationDataIsolationEnabled ||
            (db.CurrentOrganization.CompanyId != null &&
                (db.CurrentOrganization.BranchId == null || x.BranchId == db.CurrentOrganization.BranchId));
}

public class CompanyOwnedInterceptor(ICurrentOrganization current, IOptions<OrganizationDataOptions> options) : SaveChangesInterceptor
{
    private void Apply(DbContext? db)
    {
        if (!options.Value.Enabled || db is null) return;
        foreach (var entry in db.ChangeTracker.Entries<ICompanyOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            var company = current.RequireCompanyId();
            if (entry.State == EntityState.Added) entry.Entity.CompanyId ??= company;
            if (entry.Entity.CompanyId != company || entry.State != EntityState.Added &&
                entry.Property(nameof(ICompanyOwned.CompanyId)).OriginalValue is Guid original && original != company)
                throw new RamshaErrorException((RamshaResultStatus)403, "Cross-company ownership changes are not allowed.");
        }
    }
    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result) { Apply(data.Context); return result; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    { Apply(data.Context); return ValueTask.FromResult(result); }
}

public class BranchOwnedInterceptor(ICurrentOrganization current, IOptions<OrganizationDataOptions> options) : SaveChangesInterceptor
{
    private void Apply(DbContext? db)
    {
        if (!options.Value.Enabled || db is null) return;
        foreach (var entry in db.ChangeTracker.Entries<IBranchOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            if (entry.Entity is not ICompanyOwned)
                throw new InvalidOperationException("Branch-owned entities must also implement ICompanyOwned.");
            if (entry.State == EntityState.Added)
            {
                var branch = current.RequireBranchId();
                entry.Entity.BranchId ??= branch;
                if (entry.Entity.BranchId != branch)
                    throw new RamshaErrorException((RamshaResultStatus)403, "Cross-branch writes are not allowed.");
            }
            else
            {
                if (entry.Entity.BranchId is null || current.BranchId is { } branch && entry.Entity.BranchId != branch ||
                    entry.Property(nameof(IBranchOwned.BranchId)).IsModified)
                    throw new RamshaErrorException((RamshaResultStatus)403, "Branch ownership cannot be reassigned.");
            }
        }
    }
    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result) { Apply(data.Context); return result; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    { Apply(data.Context); return ValueTask.FromResult(result); }
}
