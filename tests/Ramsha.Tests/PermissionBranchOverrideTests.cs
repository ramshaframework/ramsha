using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Organization.Permissions;
using Ramsha.Permissions.Shared;

namespace Ramsha.Tests;

public sealed class PermissionBranchOverrideTests
{
    [Theory]
    [InlineData(false, PermissionStatus.None, false)]
    [InlineData(true, PermissionStatus.None, true)]
    [InlineData(false, PermissionStatus.Allow, true)]
    [InlineData(true, PermissionStatus.Allow, true)]
    [InlineData(false, PermissionStatus.Deny, false)]
    [InlineData(true, PermissionStatus.Deny, false)]
    public async Task User_chain_applies_branch_state_before_company_baseline(bool baseline, PermissionStatus local, bool expected)
    {
        using var fixture = new Fixture();
        fixture.Store.Set("UC", ScopedPermissionKey.BuildUserCompany(fixture.User, fixture.Company), baseline ? PermissionStatus.Allow : PermissionStatus.None);
        fixture.Store.Set("UCB", ScopedPermissionKey.BuildUserCompanyBranch(fixture.User, fixture.Company, fixture.Branch), local);
        using var scope = fixture.Current.Change(fixture.Company, fixture.Branch);
        var company = await new UserCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context);
        var branch = await new UserCompanyBranchPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context);
        Assert.NotEqual(PermissionStatus.Deny, company);
        Assert.NotEqual(PermissionStatus.Deny, branch);
        Assert.Equal(expected, company == PermissionStatus.Allow || branch == PermissionStatus.Allow);
    }

    [Theory]
    [InlineData(false, PermissionStatus.None, false)]
    [InlineData(true, PermissionStatus.None, true)]
    [InlineData(false, PermissionStatus.Allow, true)]
    [InlineData(true, PermissionStatus.Allow, true)]
    [InlineData(false, PermissionStatus.Deny, false)]
    [InlineData(true, PermissionStatus.Deny, false)]
    public async Task Branch_role_inherits_RC_and_overrides_only_its_own_chain(bool baseline, PermissionStatus local, bool expected)
    {
        using var fixture = new Fixture();
        fixture.Store.Set("RC", ScopedPermissionKey.BuildRoleCompany("Accountant", fixture.Company), baseline ? PermissionStatus.Allow : PermissionStatus.None);
        fixture.Store.Set("RCB", ScopedPermissionKey.BuildRoleCompanyBranch("Accountant", fixture.Company, fixture.Branch), local);
        using var scope = fixture.Current.Change(fixture.Company, fixture.Branch);
        var company = await new RoleCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context);
        var branch = await new RoleCompanyBranchPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context);
        Assert.NotEqual(PermissionStatus.Deny, company);
        Assert.NotEqual(PermissionStatus.Deny, branch);
        Assert.Equal(expected, company == PermissionStatus.Allow || branch == PermissionStatus.Allow);
    }

    [Fact]
    public async Task Company_role_also_obeys_its_branch_override()
    {
        using var fixture = new Fixture();
        fixture.Evaluation.Setup(x => x.GetCompanyRolesForBranchAsync(fixture.User, fixture.Company, fixture.Branch, default))
            .ReturnsAsync(new[] { "Accountant" });
        fixture.Evaluation.Setup(x => x.GetBranchRoleNamesAsync(fixture.User, fixture.Company, fixture.Branch, default))
            .ReturnsAsync(Array.Empty<string>());
        fixture.Store.Set("RC", ScopedPermissionKey.BuildRoleCompany("Accountant", fixture.Company), PermissionStatus.Allow);
        fixture.Store.Set("RCB", ScopedPermissionKey.BuildRoleCompanyBranch("Accountant", fixture.Company, fixture.Branch), PermissionStatus.Deny);
        using var scope = fixture.Current.Change(fixture.Company, fixture.Branch);
        Assert.Equal(PermissionStatus.None, await new RoleCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        fixture.Store.Set("RCB", ScopedPermissionKey.BuildRoleCompanyBranch("Accountant", fixture.Company, fixture.Branch), PermissionStatus.Allow);
        Assert.Equal(PermissionStatus.Allow, await new RoleCompanyBranchPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
    }

    [Fact]
    public async Task Denying_one_role_does_not_veto_another_role_or_direct_user_chain()
    {
        using var fixture = new Fixture();
        fixture.Evaluation.Setup(x => x.GetBranchRoleNamesAsync(fixture.User, fixture.Company, fixture.Branch, default))
            .ReturnsAsync(new[] { "Accountant", "Manager" });
        foreach (var role in new[] { "Accountant", "Manager" })
            fixture.Store.Set("RC", ScopedPermissionKey.BuildRoleCompany(role, fixture.Company), PermissionStatus.Allow);
        fixture.Store.Set("RCB", ScopedPermissionKey.BuildRoleCompanyBranch("Accountant", fixture.Company, fixture.Branch), PermissionStatus.Deny);
        fixture.Store.Set("UC", ScopedPermissionKey.BuildUserCompany(fixture.User, fixture.Company), PermissionStatus.Allow);
        fixture.Store.Set("UCB", ScopedPermissionKey.BuildUserCompanyBranch(fixture.User, fixture.Company, fixture.Branch), PermissionStatus.Deny);
        using var scope = fixture.Current.Change(fixture.Company, fixture.Branch);
        Assert.Equal(PermissionStatus.Allow, await new RoleCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        Assert.Equal(PermissionStatus.None, await new UserCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        fixture.Store.Set("UCB", ScopedPermissionKey.BuildUserCompanyBranch(fixture.User, fixture.Company, fixture.Branch), PermissionStatus.None);
        Assert.Equal(PermissionStatus.Allow, await new UserCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
    }

    [Fact]
    public async Task Branch_role_does_not_become_a_company_wide_role_and_inaccessible_scope_fails_closed()
    {
        using var fixture = new Fixture();
        fixture.Store.Set("RC", ScopedPermissionKey.BuildRoleCompany("Accountant", fixture.Company), PermissionStatus.Allow);
        using (fixture.Current.Change(fixture.Company))
            Assert.Equal(PermissionStatus.None, await new RoleCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        fixture.Evaluation.Setup(x => x.HasScopeAccessAsync(fixture.User, fixture.Company, fixture.Branch, default)).ReturnsAsync(false);
        using (fixture.Current.Change(fixture.Company, fixture.Branch))
        {
            Assert.Equal(PermissionStatus.None, await new RoleCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
            Assert.Equal(PermissionStatus.None, await new RoleCompanyBranchPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
            Assert.Equal(PermissionStatus.None, await new UserCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
            Assert.Equal(PermissionStatus.None, await new UserCompanyBranchPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        }
    }

    [Fact]
    public async Task Inheritance_can_be_disabled_without_disabling_explicit_branch_states()
    {
        using var fixture = new Fixture(PermissionPolicySnapshot.Default with
            { RoleCompanyInheritance = false, UserCompanyInheritance = false, BranchOverrideManagement = false });
        fixture.Store.Set("RC", ScopedPermissionKey.BuildRoleCompany("Accountant", fixture.Company), PermissionStatus.Allow);
        fixture.Store.Set("UC", ScopedPermissionKey.BuildUserCompany(fixture.User, fixture.Company), PermissionStatus.Allow);
        using var scope = fixture.Current.Change(fixture.Company, fixture.Branch);
        Assert.Equal(PermissionStatus.None, await new RoleCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        Assert.Equal(PermissionStatus.None, await new UserCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        fixture.Store.Set("RCB", ScopedPermissionKey.BuildRoleCompanyBranch("Accountant", fixture.Company, fixture.Branch), PermissionStatus.Allow);
        fixture.Store.Set("UCB", ScopedPermissionKey.BuildUserCompanyBranch(fixture.User, fixture.Company, fixture.Branch), PermissionStatus.Allow);
        Assert.Equal(PermissionStatus.Allow, await new RoleCompanyBranchPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        Assert.Equal(PermissionStatus.Allow, await new UserCompanyBranchPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
    }

    [Fact]
    public async Task Freezing_branch_management_does_not_ignore_stored_denials()
    {
        using var fixture = new Fixture(PermissionPolicySnapshot.Default with { BranchOverrideManagement = false });
        fixture.Store.Set("RC", ScopedPermissionKey.BuildRoleCompany("Accountant", fixture.Company), PermissionStatus.Allow);
        fixture.Store.Set("RCB", ScopedPermissionKey.BuildRoleCompanyBranch("Accountant", fixture.Company, fixture.Branch), PermissionStatus.Deny);
        fixture.Store.Set("UC", ScopedPermissionKey.BuildUserCompany(fixture.User, fixture.Company), PermissionStatus.Allow);
        fixture.Store.Set("UCB", ScopedPermissionKey.BuildUserCompanyBranch(fixture.User, fixture.Company, fixture.Branch), PermissionStatus.Deny);
        using var scope = fixture.Current.Change(fixture.Company, fixture.Branch);
        Assert.Equal(PermissionStatus.None, await new RoleCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
        Assert.Equal(PermissionStatus.None, await new UserCompanyPermissionValueResolver(fixture.Services).ResolveAsync(fixture.Context));
    }

    private sealed class Fixture : IDisposable
    {
        public Guid User { get; } = Guid.NewGuid();
        public Guid Company { get; } = Guid.NewGuid();
        public Guid Branch { get; } = Guid.NewGuid();
        public CurrentOrganization Current { get; } = new();
        public StateStore Store { get; } = new();
        public Mock<IScopedPermissionEvaluation> Evaluation { get; } = new();
        public ServiceProvider Services { get; }
        public PermissionResolveContext Context { get; }
        public Fixture(PermissionPolicySnapshot? policy = null)
        {
            Evaluation.Setup(x => x.IsActiveUserAsync(User, default)).ReturnsAsync(true);
            Evaluation.Setup(x => x.HasScopeAccessAsync(User, Company, Branch, default)).ReturnsAsync(true);
            Evaluation.Setup(x => x.HasAllBranchesAccessAsync(User, Company, default)).ReturnsAsync(true);
            Evaluation.Setup(x => x.GetCompanyRolesForBranchAsync(User, Company, Branch, default)).ReturnsAsync(Array.Empty<string>());
            Evaluation.Setup(x => x.GetCompanyRoleNamesAsync(User, Company, default)).ReturnsAsync(Array.Empty<string>());
            Evaluation.Setup(x => x.GetBranchRoleNamesAsync(User, Company, Branch, default)).ReturnsAsync(new[] { "Accountant" });
            var services = new ServiceCollection().AddSingleton(Evaluation.Object).AddSingleton<ICurrentOrganization>(Current)
                .AddSingleton<IPermissionStore>(Store);
            if (policy is not null)
            {
                var policies = new Mock<IPermissionPolicyAccessor>();
                policies.Setup(x => x.GetAsync()).ReturnsAsync(policy);
                services.AddSingleton(policies.Object);
            }
            Services = services.BuildServiceProvider();
            Context = new(new PermissionDefinition { Name = "Invoices:Create" }, new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, User.ToString("D"))], "test")));
        }
        public void Dispose() => Services.Dispose();
    }
    private sealed class StateStore : IPermissionStore, IPermissionStateStore
    {
        private readonly Dictionary<(string, string), PermissionStatus> states = new();
        public void Set(string provider, string key, PermissionStatus state) => states[(provider, key)] = state;
        public Task<PermissionStatus> GetStateAsync(string permissionName, string providerName, string providerKey)
            => Task.FromResult(states.GetValueOrDefault((providerName, providerKey)));
        public async Task<bool> IsAssignedAsync(string permissionName, string providerName, string providerKey)
            => await GetStateAsync(permissionName, providerName, providerKey) == PermissionStatus.Allow;
    }
}
