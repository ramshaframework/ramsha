using Ramsha.Organization.Shared;
using Ramsha.Permissions.Shared;
using System.Security.Claims;
using Ramsha.Authorization;
using Ramsha.Security.Claims;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Application;
using Ramsha.Organization.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Persistence;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Persistence;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Organization;
using Ramsha.Permissions.Persistence;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public class PermissionRoleLifecycleTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Global_roles_remain_global_and_scoped_roles_only_add_permissions_in_their_scope(bool global, bool scoped)
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>();
        var globalRole = new RamshaIdentityRole(Guid.NewGuid(), "GlobalReader");
        var scopedRole = new RamshaIdentityRole(Guid.NewGuid(), "ScopedWriter");
        Assert.True((await roles.CreateAsync(globalRole)).Succeeded);
        Assert.True((await roles.CreateAsync(scopedRole)).Succeeded);
        var user = CreateActor();
        if (global) user.AddRole(globalRole.Id);
        await services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>().AddAsync(user);
        var companyA = new Company("A", "A"); var companyB = new Company("B", "B");
        await services.GetRequiredService<IRepository<Company>>().AddRangeAsync([companyA, companyB]);
        var branchA = new Branch(companyA.Id, "A1", "A1"); var otherBranch = new Branch(companyA.Id, "A2", "A2");
        var branchB = new Branch(companyB.Id, "B1", "B1");
        await services.GetRequiredService<IRepository<Branch>>().AddRangeAsync([branchA, otherBranch, branchB]);
        await services.GetRequiredService<IRepository<UserCompanyAccess>>().AddRangeAsync([
            new(user.Id, companyA.Id, BranchAccessMode.AllBranches), new(user.Id, companyB.Id, BranchAccessMode.AllBranches)]);
        if (scoped)
            await services.GetRequiredService<IRepository<RoleBranchAssignment>>().AddAsync(new(user.Id, scopedRole.Id, companyA.Id, branchA.Id));
        await database.Work.Current!.SaveChangesAsync();
        var grants = services.GetRequiredService<IPermissionManager>();
        Assert.True((await grants.AssignAsync("test:read", "R", globalRole.Name)).Succeeded);
        Assert.True((await grants.AssignAsync("test:scoped", "RCB", Ramsha.Permissions.Shared.ScopedPermissionKey.BuildRoleCompanyBranch(scopedRole.Name, companyA.Id, branchA.Id))).Succeeded);
        Assert.True((await grants.AssignAsync("test:read", "R", scopedRole.Name)).Succeeded);
        // Both membership types must respect U-only definitions, even with an old/invalid R row.
        await services.GetRequiredService<IPermissionRepository>().AddRangeAsync([
            new Permission { Id = Guid.NewGuid(), Name = "test:userOnly", ProviderName = "R", ProviderKey = globalRole.Name },
            new Permission { Id = Guid.NewGuid(), Name = "test:userOnly", ProviderName = "R", ProviderKey = scopedRole.Name }]);
        await database.Work.Current!.SaveChangesAsync();
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id.ToString("D")) };
        if (global) claims.Add(new(ClaimTypes.Role, globalRole.Name));
        var actor = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        using var principal = services.GetRequiredService<IPrincipalAccessor>().Change(actor);
        var checker = services.GetRequiredService<IPermissionChecker>();
        var current = services.GetRequiredService<ICurrentOrganization>();
        var snapshots = services.GetRequiredService<IEffectivePermissionsService>();
        foreach (var (company, branch, scopedApplies) in new (Guid?, Guid?, bool)[] {
            (null, null, false), (companyA.Id, null, false), (companyA.Id, branchA.Id, scoped),
            (companyA.Id, otherBranch.Id, false), (companyB.Id, branchB.Id, false) })
        {
            using var scope = current.Change(company, branch);
            Assert.Equal(global, await checker.IsAssignedAsync(actor, "test:read"));
            Assert.Equal(scopedApplies, await checker.IsAssignedAsync(actor, "test:scoped"));
            Assert.False(await checker.IsAssignedAsync(actor, "test:userOnly"));
            var result = await snapshots.GetForCurrentUserAsync(new() { CompanyId = company, BranchId = branch });
            Assert.True(result.Succeeded); Assert.NotNull(result.Value);
            Assert.Equal(global, result.Value.GrantedPermissions.Contains("test:read"));
            Assert.Equal(scopedApplies, result.Value.GrantedPermissions.Contains("test:scoped"));
            Assert.Equal(global, result.Value.EffectiveRoles.Contains(globalRole.Name));
            Assert.Equal(scopedApplies, result.Value.EffectiveRoles.Contains(scopedRole.Name));
            Assert.Equal(company, current.CompanyId); Assert.Equal(branch, current.BranchId);
        }
        var inaccessible = await snapshots.GetForCurrentUserAsync(new() { CompanyId = Guid.NewGuid() });
        Assert.False(inaccessible.Succeeded); Assert.Equal(RamshaResultStatus.Forbidden, inaccessible.Status);
        // A global role grant does not manufacture organization membership.
        Assert.False(await services.GetRequiredService<IOrganizationScopeAccessValidator>().HasScopeAccessAsync(user.Id, Guid.NewGuid(), null));
    }

    [Fact]
    public async Task Organization_integration_keeps_global_UserRole_self_escalation_protection_without_role_claims()
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var role = new RamshaIdentityRole(Guid.NewGuid(), "OwnGlobalRole");
        Assert.True((await services.GetRequiredService<RoleManager<RamshaIdentityRole>>().CreateAsync(role)).Succeeded);
        var actor = CreateActor(); actor.AddRole(role.Id);
        await services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>().AddAsync(actor);
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IPermissionManager>().AssignAsync(PermissionManagementPermissions.ManageGlobal, "U", actor.Id.ToString("D"));
        using var principal = services.GetRequiredService<IPrincipalAccessor>().Change(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString("D"))], "test")));
        Assert.True(await services.GetRequiredService<IUserFinder<Guid>>().HasRoleAsync(actor.Id, role.Id));
        await Assert.ThrowsAsync<RamshaErrorException>(() => services.GetRequiredService<IPermissionsService>().AssignAsync("test:read", "R", role.Name));
    }

    [Fact]
    public async Task Scope_only_permission_cannot_be_promoted_into_own_global_role_and_provider_catalog_stays_unique()
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var role = new RamshaIdentityRole(Guid.NewGuid(), "OwnRole");
        Assert.True((await services.GetRequiredService<RoleManager<RamshaIdentityRole>>().CreateAsync(role)).Succeeded);
        var actor = CreateActor(); actor.AddRole(role.Id);
        await services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>().AddAsync(actor);
        var company = new Company("A", "A"); var branch = new Branch(company.Id, "A1", "A1");
        await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
        await services.GetRequiredService<IRepository<Branch>>().AddAsync(branch);
        await services.GetRequiredService<IRepository<UserCompanyAccess>>().AddAsync(new(actor.Id, company.Id, BranchAccessMode.AllBranches));
        await database.Work.Current!.SaveChangesAsync();
        var grants = services.GetRequiredService<IPermissionManager>();
        await grants.AssignAsync(PermissionManagementPermissions.ManageGlobal, "U", actor.Id.ToString("D"));
        await grants.AssignAsync("test:read", "UCB", Ramsha.Permissions.Shared.ScopedPermissionKey.BuildUserCompanyBranch(actor.Id, company.Id, branch.Id));
        var principalValue = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString("D"))], "test"));
        using var principal = services.GetRequiredService<IPrincipalAccessor>().Change(principalValue);
        var current = services.GetRequiredService<ICurrentOrganization>();
        using var scope = current.Change(company.Id, branch.Id);
        Assert.True(await services.GetRequiredService<IPermissionChecker>().IsAssignedAsync(principalValue, "test:read"));
        var permissions = services.GetRequiredService<IPermissionsService>();
        await Assert.ThrowsAsync<RamshaErrorException>(() => permissions.AssignAsync("test:read", "R", role.Name));
        Assert.Equal(company.Id, current.CompanyId); Assert.Equal(branch.Id, current.BranchId);
        var providers = await permissions.GetProvidersAsync();
        Assert.Equal(1, providers.Count(p => p.Name == "R"));
        var definitions = await permissions.GetDefinitionsAsync();
        Assert.All(definitions, definition => Assert.Equal(definition.Providers.Count, definition.Providers.Distinct(StringComparer.Ordinal).Count()));
    }

    [Fact]
    public async Task Same_role_can_be_company_access_for_one_user_and_branch_access_for_another_without_cross_provider_fallback()
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var role = new RamshaIdentityRole(Guid.NewGuid(), "Accountant");
        Assert.True((await services.GetRequiredService<RoleManager<RamshaIdentityRole>>().CreateAsync(role)).Succeeded);
        var alice = CreateActor(); var bob = new RamshaIdentityUser(Guid.NewGuid(), "Bob")
            { Email = "bob@example.test", PasswordHash = "test-hash", SecurityStamp = "test-stamp", NormalizedUserName = "BOB" };
        await services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>().AddRangeAsync([alice, bob]);
        var a = new Company("A", "A"); var b = new Company("B", "B");
        var a1 = new Branch(a.Id, "A1", "A1"); var a2 = new Branch(a.Id, "A2", "A2"); var b1 = new Branch(b.Id, "B1", "B1");
        await services.GetRequiredService<IRepository<Company>>().AddRangeAsync([a, b]);
        await services.GetRequiredService<IRepository<Branch>>().AddRangeAsync([a1, a2, b1]);
        await services.GetRequiredService<IRepository<UserCompanyAccess>>().AddRangeAsync([
            new(alice.Id, a.Id, BranchAccessMode.AllBranches), new(alice.Id, b.Id, BranchAccessMode.AllBranches),
            new(bob.Id, a.Id, BranchAccessMode.AllBranches), new(bob.Id, b.Id, BranchAccessMode.AllBranches)]);
        var companyAccess = new RoleCompanyAssignment(alice.Id, role.Id, a.Id);
        var branchAccess = new RoleBranchAssignment(bob.Id, role.Id, b.Id, b1.Id);
        await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().AddAsync(companyAccess);
        await services.GetRequiredService<IRepository<RoleBranchAssignment>>().AddAsync(branchAccess);
        await database.Work.Current!.SaveChangesAsync();
        var grants = services.GetRequiredService<IPermissionManager>();
        Assert.True((await grants.AssignAsync("test:company", "RC", ScopedPermissionKey.BuildRoleCompany(role.Name, a.Id))).Succeeded);
        Assert.True((await grants.AssignAsync("test:scoped", "RCB", ScopedPermissionKey.BuildRoleCompanyBranch(role.Name, b.Id, b1.Id))).Succeeded);
        // Global R stays independent. A branch assignment now inherits the same role's company RC baseline.
        await grants.AssignAsync("test:read", "R", role.Name);
        await grants.AssignAsync("test:read", "RC", ScopedPermissionKey.BuildRoleCompany(role.Name, b.Id));
        var checker = services.GetRequiredService<IPermissionChecker>(); var current = services.GetRequiredService<ICurrentOrganization>();
        foreach (var (user, company, branch, companyPermission, branchPermission) in new (Guid, Guid, Guid?, bool, bool)[] {
            (alice.Id, a.Id, null, true, false), (alice.Id, a.Id, a1.Id, true, false), (alice.Id, a.Id, a2.Id, true, false),
            (alice.Id, b.Id, b1.Id, false, false), (bob.Id, a.Id, a1.Id, false, false), (bob.Id, b.Id, b1.Id, false, true),
            (bob.Id, b.Id, null, false, false) })
        {
            var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString("D"))], "test"));
            using var principal = services.GetRequiredService<IPrincipalAccessor>().Change(actor);
            using var scope = current.Change(company, branch);
            Assert.Equal(companyPermission, await checker.IsAssignedAsync(actor, "test:company"));
            Assert.Equal(branchPermission, await checker.IsAssignedAsync(actor, "test:scoped"));
            Assert.Equal(user == bob.Id && company == b.Id && branch == b1.Id,
                await checker.IsAssignedAsync(actor, "test:read"));
            var snapshot = await services.GetRequiredService<IEffectivePermissionsService>().GetForCurrentUserAsync(new() { CompanyId = company, BranchId = branch });
            Assert.True(snapshot.Succeeded); Assert.NotNull(snapshot.Value);
            Assert.Equal(companyPermission, snapshot.Value.GrantedPermissions.Contains("test:company"));
            Assert.Equal(branchPermission, snapshot.Value.GrantedPermissions.Contains("test:scoped"));
        }
        companyAccess.Update(false, null); branchAccess.Update(true, DateTimeOffset.UtcNow.AddDays(-1));
        await database.Work.Current!.SaveChangesAsync(); services.GetRequiredService<IPermissionEvaluationCacheInvalidator>().Clear();
        using (current.Change(a.Id, a1.Id)) Assert.False(await checker.IsAssignedAsync(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, alice.Id.ToString("D"))], "test")), "test:company"));
        using (current.Change(b.Id, b1.Id)) Assert.False(await checker.IsAssignedAsync(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, bob.Id.ToString("D"))], "test")), "test:scoped"));
    }

    [Fact]
    public async Task Identity_deletion_cleans_both_access_tables_transactionally_without_mutating_R_RC_RCB_grants()
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>(); var role = new RamshaIdentityRole(Guid.NewGuid(), "Before");
         Assert.True((await roles.CreateAsync(role)).Succeeded);
        var company = new Company("A", "A"); var branch = new Branch(company.Id, "A1", "A1");
        await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
        await services.GetRequiredService<IRepository<Branch>>().AddAsync(branch);
        await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().AddAsync(new(Guid.NewGuid(), role.Id, company.Id));
        await services.GetRequiredService<IRepository<RoleBranchAssignment>>().AddAsync(new(Guid.NewGuid(), role.Id, company.Id, branch.Id));
        await database.Work.Current!.SaveChangesAsync();
        var grants = services.GetRequiredService<IPermissionManager>();
        await grants.AssignAsync("test:read", "R", "Before");
        await grants.AssignAsync("test:company", "RC", ScopedPermissionKey.BuildRoleCompany("Before", company.Id));
        await grants.AssignAsync("test:scoped", "RCB", ScopedPermissionKey.BuildRoleCompanyBranch("Before", company.Id, branch.Id));
        var tracked = await roles.FindByIdAsync(role.Id.ToString("D")); Assert.NotNull(tracked); tracked.Name = "After";
        Assert.True((await roles.UpdateAsync(tracked)).Succeeded);
        await database.Work.Current!.SaveChangesAsync();
        var rows = await services.GetRequiredService<IPermissionRepository>().ReadOnlyListAsync();
        Assert.Contains(rows, x => x.ProviderName == "R" && x.ProviderKey == "Before");
        Assert.Contains(rows, x => x.ProviderName == "RC" && x.ProviderKey == ScopedPermissionKey.BuildRoleCompany("Before", company.Id));
        Assert.Contains(rows, x => x.ProviderName == "RCB" && x.ProviderKey == ScopedPermissionKey.BuildRoleCompanyBranch("Before", company.Id, branch.Id));
        using (var parent = database.Work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true))
        {
            var deleting = await roles.FindByIdAsync(role.Id.ToString("D")); Assert.NotNull(deleting);
            Assert.True((await roles.DeleteAsync(deleting)).Succeeded); await parent.RollbackAsync();
        }
        Assert.Equal(3, await services.GetRequiredService<IPermissionRepository>().CountAsync());
        Assert.Single(await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().ReadOnlyListAsync());
        Assert.Single(await services.GetRequiredService<IRepository<RoleBranchAssignment>>().ReadOnlyListAsync());
        var loaded = await roles.FindByIdAsync(role.Id.ToString("D")); Assert.NotNull(loaded);
        Assert.True((await roles.DeleteAsync(loaded)).Succeeded);
        Assert.Equal(3, await services.GetRequiredService<IPermissionRepository>().CountAsync());
        Assert.Empty(await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().ReadOnlyListAsync());
        Assert.Empty(await services.GetRequiredService<IRepository<RoleBranchAssignment>>().ReadOnlyListAsync());
    }

    [Fact]
    public async Task Role_access_management_and_permission_target_resolution_use_the_two_tables_and_exact_grant_families()
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var role = new RamshaIdentityRole(Guid.NewGuid(), "ScopedAccountant");
        Assert.True((await services.GetRequiredService<RoleManager<RamshaIdentityRole>>().CreateAsync(role)).Succeeded);
        var actor = CreateActor(); var target = new RamshaIdentityUser(Guid.NewGuid(), "Target")
            { Email = "target@example.test", NormalizedUserName = "TARGET", PasswordHash = "test-hash", SecurityStamp = "test-stamp" };
        await services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>().AddRangeAsync([actor, target]);
        var company = new Company("A", "A"); var branch = new Branch(company.Id, "A1", "A1");
        await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
        await services.GetRequiredService<IRepository<Branch>>().AddAsync(branch);
        await services.GetRequiredService<IRepository<UserCompanyAccess>>().AddAsync(new(target.Id, company.Id, BranchAccessMode.AllBranches));
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IPermissionManager>().AssignAsync(PermissionManagementPermissions.ManageGlobal, "U", actor.Id.ToString("D"));
        using var principal = services.GetRequiredService<IPrincipalAccessor>().Change(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString("D"))], "test")));
        var resolver = services.GetRequiredService<IPermissionTargetResolverService>();
        var companyTarget = await resolver.ResolveAsync(new() { ProviderName = "RC", RoleId = role.Id, CompanyId = company.Id });
        var branchTarget = await resolver.ResolveAsync(new() { ProviderName = "RCB", RoleId = role.Id, CompanyId = company.Id, BranchId = branch.Id });
        Assert.True(companyTarget.Succeeded); Assert.NotNull(companyTarget.Value);
        Assert.True(branchTarget.Succeeded); Assert.NotNull(branchTarget.Value);
        Assert.Equal(ScopedPermissionKey.BuildRoleCompany(role.Name, company.Id), companyTarget.Value.ProviderKey);
        Assert.Equal(ScopedPermissionKey.BuildRoleCompanyBranch(role.Name, company.Id, branch.Id), branchTarget.Value.ProviderKey);
        var permissions = services.GetRequiredService<IPermissionsService>();
        Assert.True((await permissions.AssignAsync("test:company", "RC", companyTarget.Value.ProviderKey)).Succeeded);
        Assert.True((await permissions.AssignAsync("test:scoped", "RCB", branchTarget.Value.ProviderKey)).Succeeded);
        Assert.False((await permissions.AssignAsync("test:userOnly", "RC", companyTarget.Value.ProviderKey)).Succeeded);
        var access = services.GetRequiredService<IOrganizationRoleAssignmentService>();
        var companyAccess = await access.CreateAsync(new(target.Id, role.Id, company.Id));
        var branchAccess = await access.CreateAsync(new(target.Id, role.Id, company.Id, branch.Id));
        Assert.Single(await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().ReadOnlyListAsync());
        Assert.Single(await services.GetRequiredService<IRepository<RoleBranchAssignment>>().ReadOnlyListAsync());
        Assert.Single(await access.GetAsync(target.Id, company.Id)); Assert.Single(await access.GetAsync(target.Id, company.Id, branch.Id));
        await Assert.ThrowsAsync<RamshaErrorException>(() => access.CreateAsync(new(target.Id, role.Id, company.Id)));
        await access.UpdateAsync(companyAccess.Id, new(false, null));
        Assert.False((await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().ReadOnlyListAsync()).Single().IsActive);
        await access.DeleteAsync(companyAccess.Id); await access.DeleteAsync(branchAccess.Id);
        Assert.Empty(await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().ReadOnlyListAsync());
        Assert.Empty(await services.GetRequiredService<IRepository<RoleBranchAssignment>>().ReadOnlyListAsync());
        var audit = await services.GetRequiredService<IPermissionAuditRepository>().ReadOnlyListAsync();
        Assert.Contains(audit, row => row.ProviderName == "RC" && row.CompanyId == company.Id);
        Assert.Contains(audit, row => row.ProviderName == "RCB" && row.CompanyId == company.Id && row.BranchId == branch.Id);
    }

    private static RamshaIdentityUser CreateActor() => new(Guid.NewGuid(), "Actor")
    {
        Email = "actor@example.test", NormalizedUserName = "ACTOR",
        PasswordHash = "test-only-hash", SecurityStamp = "test-only-stamp"
    };

    public sealed class AdditiveRoleDefinitions : IPermissionDefinitionProvider
    {
        public void Define(IPermissionDefinitionContext context) => context.Group("additiveRoles", group =>
        {
            group.Permission("test:company").WithProviders(["RC"]);
            group.Permission("test:scoped").WithProviders(["RCB"]);
            group.Permission("test:userOnly").WithProviders(["U"]);
        });
    }

    [Fact]
    public async Task Organization_cleans_role_links_without_activating_Permissions_workspace()
    {
        await using var database = new Database(permissions: false); database.Initialize(); var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>(); var role = new RamshaIdentityRole(Guid.NewGuid(), "PlainOrganization");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        var company = new Company("ORG", "Org");
        await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().AddAsync(new(Guid.NewGuid(), role.Id, company.Id));
        await database.Work.Current!.SaveChangesAsync();
        using (var parent = database.Work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true))
        {
            var tracked = await roles.FindByIdAsync(role.Id.ToString()); Assert.NotNull(tracked);
            Assert.True((await roles.DeleteAsync(tracked)).Succeeded); await parent.RollbackAsync();
        }
        Assert.NotNull(await services.GetRequiredService<IRoleFinder<Guid>>().FindAsync(role.Id));
        Assert.Single(await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().ReadOnlyListAsync());
        var loaded = await roles.FindByIdAsync(role.Id.ToString()); Assert.NotNull(loaded);
        Assert.True((await roles.DeleteAsync(loaded)).Succeeded);
        Assert.Empty(await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().ReadOnlyListAsync());
    }

    [Fact]
    public async Task Identity_manager_updates_roles_and_cleans_access_without_rewriting_permission_grants()
    {
        await using var database = new Database(); database.Initialize();
        var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>();
        var role = new RamshaIdentityRole(Guid.NewGuid(), "OldName");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        Assert.True((await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read", "R", "OldName")).Succeeded);
        var company = new Company("TEST", "Test");
        await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().AddAsync(new(Guid.NewGuid(),role.Id,company.Id));
        await database.Work.Current!.SaveChangesAsync();
        var loaded = await roles.FindByIdAsync(role.Id.ToString("D")); Assert.NotNull(loaded); loaded.Name="NewName";
        Assert.True((await roles.UpdateAsync(loaded)).Succeeded);
        await database.Work.Current!.SaveChangesAsync();
        var grants = services.GetRequiredService<IPermissionRepository>();
        Assert.True(await grants.AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "OldName"));
        Assert.False(await grants.AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "NewName"));
        Assert.True((await roles.DeleteAsync(loaded)).Succeeded);
        Assert.True(await grants.AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "OldName"));
        Assert.Empty(await services.GetRequiredService<IRepository<RoleCompanyAssignment>>().ReadOnlyListAsync());
        Assert.Null(await services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole,Guid>>().ReadOnlyAsync(x=>x.Id==role.Id));
    }

    [Fact]
    public async Task Role_creation_does_not_implicitly_clean_or_reject_existing_exact_name_grants()
    {
        await using var database = new Database(); database.Initialize();
        var services=database.Services;
        Assert.True((await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read","R","Orphan")).Succeeded);
        var result=await services.GetRequiredService<RoleManager<RamshaIdentityRole>>().CreateAsync(new(Guid.NewGuid(),"Orphan"));
        Assert.True(result.Succeeded);
        await database.Work.Current!.SaveChangesAsync();
        Assert.Single(await services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole,Guid>>().ReadOnlyListAsync());
        Assert.True(await services.GetRequiredService<IPermissionRepository>().AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "Orphan"));
    }

    [Fact]
    public async Task Rolled_back_role_rename_preserves_name_and_grants()
    {
        await using var database=new Database(); database.Initialize(); var services=database.Services;
        var roles=services.GetRequiredService<RoleManager<RamshaIdentityRole>>(); var role=new RamshaIdentityRole(Guid.NewGuid(),"Before");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read","R","Before");
        var auditCount=await services.GetRequiredService<IPermissionAuditRepository>().CountAsync();
        using(var parent=database.Work.Begin(new UnitOfWorkOptions{IsTransactional=true},requiresNew:true))
        {
            var tracked=await roles.FindByIdAsync(role.Id.ToString("D")); Assert.NotNull(tracked); tracked.Name="After";
            Assert.True((await roles.UpdateAsync(tracked)).Succeeded);
            await parent.SaveChangesAsync(); await parent.RollbackAsync();
        }
        var stored=await services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole,Guid>>().ReadOnlyAsync(x=>x.Id==role.Id);
        Assert.NotNull(stored); Assert.Equal("Before",stored.Name);
        Assert.True(await services.GetRequiredService<IPermissionRepository>().AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "Before"));
        Assert.False(await services.GetRequiredService<IPermissionRepository>().AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "After"));
        Assert.Equal(auditCount,await services.GetRequiredService<IPermissionAuditRepository>().CountAsync());
    }

    [Theory]
    [InlineData("company")]
    [InlineData("branches")]
    [InlineData("global")]
    public async Task Organization_access_changes_invalidate_primed_permission_evaluation_in_the_same_scope(string operation)
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var actor = CreateActor(); var target = CreateActor();
        var users = services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>();
        await users.AddAsync(actor); await users.AddAsync(target);
        var company = new Company("CACHE", "Cache"); var branch = new Branch(company.Id, "B", "Branch");
        await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
        await services.GetRequiredService<IRepository<Branch>>().AddAsync(branch);
        if (operation == "global") await services.GetRequiredService<IRepository<GlobalOrganizationAccess>>().AddAsync(new(target.Id));
        else await services.GetRequiredService<IRepository<UserCompanyAccess>>().AddAsync(new(target.Id, company.Id, BranchAccessMode.AllBranches));
        await database.Work.Current!.SaveChangesAsync();
        var grants = services.GetRequiredService<IPermissionManager>();
        await grants.AssignAsync(OrganizationPermissions.Access.Manage, "U", actor.Id.ToString("D"));
        await grants.AssignAsync(OrganizationPermissions.Access.ManageGlobal, "U", actor.Id.ToString("D"));
        using var principal = services.GetRequiredService<IPrincipalAccessor>().Change(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString("D"))], "test")));
        var evaluation = services.GetRequiredService<IScopedPermissionEvaluation>();
        Assert.True(await evaluation.HasScopeAccessAsync(target.Id, company.Id, branch.Id));
        Assert.True(await evaluation.HasAllBranchesAccessAsync(target.Id, company.Id));
        var access = services.GetRequiredService<IOrganizationAccessService>();
        if (operation == "global") await access.RevokeGlobalAsync(target.Id);
        else if (operation == "branches") await access.SetCompanyAccessAsync(target.Id, company.Id, new(BranchAccessMode.SelectedBranches, []));
        else await access.RevokeCompanyAccessAsync(target.Id, company.Id);
        // No new request/scope and no explicit test-side Clear().
        Assert.False(await evaluation.HasScopeAccessAsync(target.Id, company.Id, branch.Id));
        Assert.False(await evaluation.HasAllBranchesAccessAsync(target.Id, company.Id));
    }

    [ConnectionString("Permissions")]
    public sealed class Context(DbContextOptions<Context> options) : RamshaEFDbContext<Context>(options),
        IPermissionsDbContext, IOrganizationDbContext,
        IIdentityDbContext<RamshaIdentityUser,RamshaIdentityRole,Guid,RamshaIdentityUserRole<Guid>,RamshaIdentityRoleClaim<Guid>,RamshaIdentityUserClaim<Guid>,RamshaIdentityUserLogin<Guid>,RamshaIdentityUserToken<Guid>>
    {
        public DbSet<Permission> Permissions=>Set<Permission>();
        public DbSet<PermissionAuditLog> PermissionAuditLogs=>Set<PermissionAuditLog>();
        public DbSet<Company> Companies=>Set<Company>(); public DbSet<Branch> Branches=>Set<Branch>();
        public DbSet<CompanyGroup> CompanyGroups=>Set<CompanyGroup>();
        public DbSet<GlobalOrganizationAccess> GlobalOrganizationAccesses=>Set<GlobalOrganizationAccess>();
        public DbSet<UserCompanyAccess> UserCompanyAccesses=>Set<UserCompanyAccess>();
        public DbSet<UserBranchAccess> UserBranchAccesses=>Set<UserBranchAccess>();
        public DbSet<RoleCompanyAssignment> RoleCompanyAssignments=>Set<RoleCompanyAssignment>();
        public DbSet<RoleBranchAssignment> RoleBranchAssignments=>Set<RoleBranchAssignment>();
        public DbSet<RamshaIdentityUser> Users=>Set<RamshaIdentityUser>(); public DbSet<RamshaIdentityRole> Roles=>Set<RamshaIdentityRole>();
        public DbSet<RamshaIdentityUserRole<Guid>> UserRoles=>Set<RamshaIdentityUserRole<Guid>>();
        public DbSet<RamshaIdentityRoleClaim<Guid>> RoleClaims=>Set<RamshaIdentityRoleClaim<Guid>>();
        public DbSet<RamshaIdentityUserClaim<Guid>> UserClaims=>Set<RamshaIdentityUserClaim<Guid>>();
        public DbSet<RamshaIdentityUserLogin<Guid>> UserLogins=>Set<RamshaIdentityUserLogin<Guid>>();
        public DbSet<RamshaIdentityUserToken<Guid>> UserTokens=>Set<RamshaIdentityUserToken<Guid>>();
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.ConfigureIdentity<RamshaIdentityUser,RamshaIdentityRole,Guid>();
            builder.ConfigureOrganization().ConfigurePermissions();
            base.OnModelCreating(builder);
        }
    }
    private sealed class Database : IAsyncDisposable
    {
        private readonly WebApplication app; private readonly IServiceScope scope;
        private readonly SqliteConnection connection=new("Data Source=:memory:"); private IUnitOfWork? unit;
        public IServiceProvider Services=>scope.ServiceProvider;
        public IUnitOfWorkManager Work=>Services.GetRequiredService<IUnitOfWorkManager>();
        public Database(bool permissions = true)
        {
            var builder=WebApplication.CreateBuilder(); builder.Configuration["ConnectionStrings:Permissions"]="Data Source=:memory:";
            builder.Services.AddRamsha(r => { r.AddIdentity(); r.AddOrganizationIdentity(); if (permissions) r.AddPermissions().AddOrganizationPermissions(); });
            builder.Services.AddScoped(_=>new DbContextOptionsBuilder<Context>().UseSqlite(connection).Options);
            builder.Services.AddRamshaDbContext<Context>(o=>o
                .ReplaceDbContext<IPermissionsDbContext>().ReplaceDbContext<IOrganizationDbContext>()
                .ReplaceDbContext<IIdentityDbContext<RamshaIdentityUser,RamshaIdentityRole,Guid,RamshaIdentityUserRole<Guid>,RamshaIdentityRoleClaim<Guid>,RamshaIdentityUserClaim<Guid>,RamshaIdentityUserLogin<Guid>,RamshaIdentityUserToken<Guid>>> ());
            builder.Services.AddTransient<AdditiveRoleDefinitions>();
            builder.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<AdditiveRoleDefinitions>());
            builder.Services.AddTransient<PermissionManagementTests.Definitions>();
            builder.Services.Configure<Ramsha.Authorization.RamshaPermissionOptions>(o=>o.DefinitionProviders.TryAdd<PermissionManagementTests.Definitions>());
            app=builder.Build(); scope=app.Services.CreateScope();
        }
        public void Initialize() { connection.Open(); Services.GetRequiredService<Context>().Database.EnsureCreated(); unit=Work.Begin(new()); }
        public async ValueTask DisposeAsync(){unit?.Dispose();scope.Dispose();await app.DisposeAsync();await connection.DisposeAsync();}
    }
}
