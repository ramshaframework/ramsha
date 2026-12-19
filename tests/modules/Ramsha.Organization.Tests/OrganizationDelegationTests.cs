using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;
using Ramsha.Security.Claims;

namespace Ramsha.Tests;

public partial class OrganizationTests
{
    private sealed class DelegatedActor
    {
        public Guid UserId { get; } = Guid.NewGuid();
        public CurrentOrganization Current { get; } = new();
        public Mock<IPrincipalAccessor> Principal { get; } = new();
        public Mock<IUserFinder<Guid>> Users { get; } = new();
        public Mock<IOrganizationScopeAccessValidator> Access { get; } = new();
        public Mock<IPermissionStore> Grants { get; } = new();
        public Mock<IPermissionChecker> Checker { get; } = new();
        public HashSet<string> Global { get; } = [];
        public HashSet<(string Permission, Guid? Company, Guid? Branch)> Scoped { get; } = [];
        public OrganizationScopeManagementAuthorizer Authorizer { get; }
        public DelegatedActor()
        {
            var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, UserId.ToString())], "test"));
            Principal.SetupGet(x => x.Principal).Returns(actor);
            Users.Setup(x => x.FindAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new UserInfo<Guid>(UserId, "manager"));
            Grants.Setup(x => x.IsAssignedAsync(It.IsAny<string>(), "U", UserId.ToString()))
                .ReturnsAsync((string name, string _, string __) => Global.Contains(name));
            Checker.Setup(x => x.IsAssignedAsync(actor, It.IsAny<string>()))
                .ReturnsAsync((ClaimsPrincipal? _, string permission) => Scoped.Contains((permission, Current.CompanyId, Current.BranchId)));
            Authorizer = new(Principal.Object, Checker.Object, Grants.Object, Users.Object, Current, Access.Object);
        }
    }

    [Fact]
    public async Task Organization_endpoint_policies_preserve_explicit_host_requirements()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddAuthorization(options => options.AddPolicy(OrganizationPermissions.Access.Manage,
            policy => policy.RequireAuthenticatedUser().RequireClaim("host-organization-admin")));
        builder.Services.AddRamsha(r => r.AddOrganization());
        await using var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        Assert.Contains(options.GetPolicy(OrganizationPermissions.Access.Manage)!.Requirements,
            x => x is ClaimsAuthorizationRequirement claim && claim.ClaimType == "host-organization-admin");
        Assert.Contains(options.GetPolicy(OrganizationPermissions.Companies.Update)!.Requirements,
            x => x is DenyAnonymousAuthorizationRequirement);
    }

    [Fact]
    public void Organization_definitions_reserve_system_operations_but_enable_exact_company_and_branch_providers()
    {
        var context = new PermissionDefinitionContext();
        new OrganizationPermissionDefinitionProvider().Define(context);
        IEnumerable<PermissionDefinition> Flatten(IEnumerable<PermissionDefinition> items)
            => items.SelectMany(x => new[] { x }.Concat(Flatten(x.Children)));
        var definitions = Flatten(context.Groups.Values.SelectMany(x => x.Permissions)).ToDictionary(x => x.Name);
        foreach (var (name, definition) in definitions)
        {
            Assert.Equal(OrganizationPermissions.ProvidersFor(name), definition.Providers);
            Assert.DoesNotContain("R", definition.Providers);
        }
        Assert.Equal(new[] { "U" }, definitions[OrganizationPermissions.Access.ManageGlobal].Providers);
        Assert.Equal(new[] { "U" }, definitions[OrganizationPermissions.Companies.Create].Providers);
        Assert.DoesNotContain("UCB", definitions[OrganizationPermissions.Companies.Update].Providers);
        Assert.Contains("UCB", definitions[OrganizationPermissions.Access.Manage].Providers);
    }

    [Fact]
    public async Task Direct_U_grants_remain_global_but_organization_global_access_does_not_grant_authority()
    {
        var f = new DelegatedActor(); var company = Guid.NewGuid();
        f.Access.Setup(x => x.HasGlobalAccessAsync(f.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, company));
        f.Global.Add(OrganizationPermissions.Access.Manage);
        await f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, company);
        await f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage); // Global directory/no target remains global.
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.ManageGlobal));
        f.Users.Setup(x => x.FindAsync(f.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new UserInfo<Guid>(f.UserId, "manager", null, true));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, company));
    }

    [Fact]
    public async Task Delegated_authorization_uses_resource_scope_restores_ambient_scope_and_requires_all_branches_for_company_operations()
    {
        var f = new DelegatedActor(); var company = Guid.NewGuid(); var other = Guid.NewGuid(); var branch = Guid.NewGuid();
        f.Access.Setup(x => x.HasScopeAccessAsync(f.UserId, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        f.Scoped.Add((OrganizationPermissions.Access.Manage, company, branch));
        f.Scoped.Add((OrganizationPermissions.Access.Manage, company, null));
        using var spoofed = f.Current.Change(other, Guid.NewGuid());
        var ambientBranch = f.Current.BranchId;
        await f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, company, branch);
        Assert.Equal(other, f.Current.CompanyId); Assert.Equal(ambientBranch, f.Current.BranchId);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, other, branch));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, company));
        f.Access.Setup(x => x.HasAllBranchesAccessAsync(f.UserId, company, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, company);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage));
        f.Scoped.Add((OrganizationPermissions.Companies.SetActive, company, null));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(OrganizationPermissions.Companies.SetActive, company));
        // Restore also happens when evaluation throws.
        f.Checker.Setup(x => x.IsAssignedAsync(f.Principal.Object.Principal, OrganizationPermissions.Access.Manage)).ThrowsAsync(new InvalidOperationException());
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, company, branch));
        Assert.Equal(other, f.Current.CompanyId); Assert.Equal(ambientBranch, f.Current.BranchId);
    }

    [Fact]
    public async Task Branch_membership_add_only_adds_authorized_branches_and_rejects_company_wide_replacement()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var target = f.AddUser(); var a = new Company("a", "A");
        var managed = new Branch(a.Id, "one", "One"); var other = new Branch(a.Id, "two", "Two");
        await f.InDatabase(db =>
        {
            db.AddRange(a, managed, other, new UserCompanyAccess(target, a.Id, BranchAccessMode.SelectedBranches),
                new UserBranchAccess(target, a.Id, other.Id)); return Task.CompletedTask;
        });
        f.Authorizer.Setup(x => x.AuthorizeAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .Returns((string permission, Guid? company, Guid? branch, CancellationToken _) =>
                permission == OrganizationPermissions.Access.Manage && company == a.Id && branch == managed.Id
                    ? Task.CompletedTask : Task.FromException(new RamshaErrorException(RamshaResultStatus.Forbidden)));
        await f.Members.AddAsync(a.Id, new(target, BranchAccessMode.SelectedBranches, [managed.Id]));
        await f.Members.AddAsync(a.Id, new(target, BranchAccessMode.SelectedBranches, [managed.Id]));
        await f.InDatabase(db =>
        {
            var ids = db.UserBranchAccesses.Where(x => x.UserId == target).Select(x => x.BranchId).ToArray();
            Assert.Equal(2, ids.Length); Assert.Contains(managed.Id, ids); Assert.Contains(other.Id, ids);
            Assert.Equal(BranchAccessMode.SelectedBranches, db.UserCompanyAccesses.Single(x => x.UserId == target).BranchAccessMode);
            return Task.CompletedTask;
        });
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.AddAsync(a.Id, new(target, BranchAccessMode.AllBranches)));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.AddAsync(a.Id, new(target, BranchAccessMode.SelectedBranches, [other.Id])));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.RemoveAsync(a.Id, target));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Services.GetRequiredService<IOrganizationAccessService>()
            .SetCompanyAccessAsync(target, a.Id, new(BranchAccessMode.SelectedBranches, [managed.Id])));
    }

    [Fact]
    public async Task Branch_members_are_projected_without_other_branch_or_company_roles_and_global_reads_keep_old_shape()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var target = f.AddUser(); var role = f.AddRole(); var a = new Company("a", "A");
        var managed = new Branch(a.Id, "one", "One"); var other = new Branch(a.Id, "two", "Two");
        await f.InDatabase(db =>
        {
            db.AddRange(a, managed, other, new UserCompanyAccess(target, a.Id, BranchAccessMode.SelectedBranches),
                new UserBranchAccess(target, a.Id, managed.Id), new UserBranchAccess(target, a.Id, other.Id),
                new RoleCompanyAssignment(target, role, a.Id), new RoleBranchAssignment(target, role, a.Id, managed.Id),
                new RoleBranchAssignment(target, role, a.Id, other.Id)); return Task.CompletedTask;
        });
        f.Authorizer.Setup(x => x.AuthorizeAsync(It.IsAny<string>(), a.Id, null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        var page = await f.Queries.GetMembersAsync(a.Id, new(BranchId: managed.Id));
        var member = Assert.Single(page.Items);
        Assert.Equal(managed.Id, Assert.Single(member.Branches).Id);
        Assert.Equal(managed.Id, Assert.Single(member.Roles).Assignment.BranchId);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.GetMembersAsync(a.Id, new()));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.GetMemberAsync(a.Id, target));
        var scoped = await f.Queries.GetBranchMemberAsync(a.Id, managed.Id, target);
        Assert.Single(scoped.Roles); Assert.Single(scoped.Branches);
        f.Authorizer.Setup(x => x.AuthorizeAsync(It.IsAny<string>(), a.Id, null, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        member = Assert.Single((await f.Queries.GetMembersAsync(a.Id, new(BranchId: managed.Id))).Items);
        Assert.Equal(2, member.Branches.Count); Assert.Equal(3, member.Roles.Count);
    }

    [Fact]
    public async Task Assignment_update_and_delete_authorize_persisted_target_not_ambient_company()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var target = f.AddUser(); var role = f.AddRole(); var a = new Company("a", "A"); var b = new Branch(a.Id, "one", "One");
        var row = new RoleBranchAssignment(target, role, a.Id, b.Id);
        await f.InDatabase(db => { db.AddRange(a, b, row); return Task.CompletedTask; });
        f.Authorizer.Setup(x => x.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Manage, a.Id, b.Id, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        var service = f.Services.GetRequiredService<IOrganizationRoleAssignmentService>();
        await Assert.ThrowsAsync<RamshaErrorException>(() => service.UpdateAsync(row.Id, new(false, null)));
        await Assert.ThrowsAsync<RamshaErrorException>(() => service.DeleteAsync(row.Id));
        f.Authorizer.Verify(x => x.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Manage, a.Id, b.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}
