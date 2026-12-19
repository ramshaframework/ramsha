using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.Identity.Domain;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Persistence;
using Ramsha.UnitOfWork.Abstractions;
using IdentityContext = Ramsha.Identity.Persistence.IdentityDbContext<Ramsha.Identity.Domain.RamshaIdentityUser, Ramsha.Identity.Domain.RamshaIdentityRole, System.Guid, Ramsha.Identity.Domain.RamshaIdentityUserRole<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityRoleClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserLogin<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserToken<System.Guid>>;

namespace Ramsha.Tests;

public class RoleDeletionAtomicityTests
{
    private sealed class CommitFailure : DbTransactionInterceptor
    {
        public bool Enabled;
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(System.Data.Common.DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => Enabled ? throw new InvalidOperationException("injected commit failure") : ValueTask.FromResult(result);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Role_and_both_assignment_tables_use_separate_contexts_but_one_physical_transaction(bool failCommit, bool independentConnection)
    {
        await using var identityConnection = new SqliteConnection("Data Source=:memory:"); await identityConnection.OpenAsync();
        await using var otherConnection = new SqliteConnection("Data Source=:memory:"); await otherConnection.OpenAsync();
        var organizationConnection = independentConnection ? otherConnection : identityConnection;
        var failure = new CommitFailure();
        var builder = WebApplication.CreateBuilder();
        // The built-in generic Identity repository resolves through its interface,
        // which uses the normal Default fallback (no replacement context here).
        builder.Configuration["ConnectionStrings:Default"] = "Data Source=:memory:";
        builder.Configuration["ConnectionStrings:RamshaIdentity"] = "Data Source=:memory:";
        builder.Configuration["ConnectionStrings:Organization"] = "Data Source=:memory:";
        builder.Services.AddScoped(_ => new DbContextOptionsBuilder<IdentityContext>().UseSqlite(identityConnection).AddInterceptors(failure).Options);
        builder.Services.AddScoped(_ => new DbContextOptionsBuilder<OrganizationDbContext>().UseSqlite(organizationConnection).Options);
        builder.Services.AddRamsha(r => r.AddIdentity().AddOrganizationIdentity());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope(); var services = scope.ServiceProvider;
        var identity = services.GetRequiredService<IdentityContext>();
        var organization = services.GetRequiredService<OrganizationDbContext>();
        Assert.NotEqual(identity.GetType(), organization.GetType());
        await identity.Database.EnsureCreatedAsync();
        await organization.Database.ExecuteSqlRawAsync(organization.Database.GenerateCreateScript());
        var work = services.GetRequiredService<IUnitOfWorkManager>();
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>();
        var role = new RamshaIdentityRole(Guid.NewGuid(), "AtomicRole");
        var company = new Company("AT", "Atomic"); var branch = new Branch(company.Id, "B", "Branch");
        using (var seed = work.Begin(new()))
        {
            var created = await roles.CreateAsync(role);
            Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(x => x.Description)));
            await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
            await services.GetRequiredService<IRepository<Branch>>().AddAsync(branch);
            await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().AddAsync(new(Guid.NewGuid(), role.Id, company.Id));
            await services.GetRequiredService<IRepository<RoleBranchAssignment>>().AddAsync(new(Guid.NewGuid(), role.Id, company.Id, branch.Id));
            await seed.CompleteAsync();
        }
        var callbacks = 0;
        using (var parent = work.Begin(new() { IsTransactional = true }))
        {
            var loaded = await roles.FindByIdAsync(role.Id.ToString("D")); Assert.NotNull(loaded);
            parent.OnCompleted(() => { callbacks++; return Task.CompletedTask; });
            if (independentConnection)
                await Assert.ThrowsAsync<InvalidOperationException>(() => roles.DeleteAsync(loaded));
            else
            {
                Assert.True((await roles.DeleteAsync(loaded)).Succeeded);
                failure.Enabled = failCommit;
                if (failCommit)
                {
                    await Assert.ThrowsAsync<InvalidOperationException>(() => parent.CompleteAsync());
                    await parent.RollbackAsync();
                }
                else await parent.CompleteAsync();
            }
        }
        failure.Enabled = false;
        var retained = failCommit || independentConnection;
        using (var check = work.Begin(new()))
        {
            Assert.Equal(retained, await roles.FindByIdAsync(role.Id.ToString("D")) is not null);
            Assert.Equal(retained ? 1 : 0, await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().CountAsync());
            Assert.Equal(retained ? 1 : 0, await services.GetRequiredService<IRepository<RoleBranchAssignment>>().CountAsync());
        }
        Assert.Equal(retained ? 0 : 1, callbacks);
    }
}
