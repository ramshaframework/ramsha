using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Organization;
using Ramsha.Permissions.Shared;

namespace Ramsha.Tests;

public class ScopedRoleResolverTests
{
    [Fact]
    public async Task Role_resolver_accepts_contract_only_evaluation_without_application_implementation()
    {
        var user = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var evaluation = new Mock<IScopedPermissionEvaluation>(MockBehavior.Strict);
        evaluation.Setup(x => x.IsActiveUserAsync(user, default)).ReturnsAsync(true);
        evaluation.Setup(x => x.HasScopeAccessAsync(user, company, branch, default)).ReturnsAsync(true);
        evaluation.Setup(x => x.GetCompanyRolesForBranchAsync(user, company, branch, default)).ReturnsAsync(new[] { "Exact:دور" });
        evaluation.Setup(x => x.GetBranchRoleNamesAsync(user, company, branch, default)).ReturnsAsync(Array.Empty<string>());
        var store = new Mock<IPermissionStore>(MockBehavior.Strict);
        store.Setup(x => x.IsAssignedAsync("test:read", "RCB", ScopedPermissionKey.BuildRoleCompanyBranch("Exact:دور", company, branch))).ReturnsAsync(false);
        store.Setup(x => x.IsAssignedAsync("test:read", "RC", ScopedPermissionKey.BuildRoleCompany("Exact:دور", company))).ReturnsAsync(true);
        var current = new CurrentOrganization();
        var services = new ServiceCollection(); services.AddSingleton(evaluation.Object); services.AddSingleton(store.Object); services.AddSingleton<ICurrentOrganization>(current);
        using var provider = services.BuildServiceProvider();
        using var scope = current.Change(company, branch);
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString("D"))], "test"));
        var result = await new RoleCompanyPermissionValueResolver(provider).ResolveAsync(new(new PermissionDefinition { Name = "test:read" }, actor));
        Assert.Equal(PermissionStatus.Allow, result);
        evaluation.VerifyAll(); store.VerifyAll();
        Assert.DoesNotContain(typeof(RoleCompanyPermissionValueResolver).Assembly.GetReferencedAssemblies(), r => r.Name == "Ramsha.Permissions.Application");
    }

    [Fact]
    public async Task Selected_branch_user_can_consume_company_role_grants_only_inside_accessible_branches()
    {
        var userId = Guid.NewGuid(); var roleId = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var users = new Mock<IUserFinder<Guid>>(); var roles = new Mock<IRoleFinder<Guid>>();
        var links = new Mock<IScopedRoleAssignmentReader>(); var access = new Mock<IOrganizationScopeAccessValidator>();
        users.Setup(x => x.FindAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(new UserInfo<Guid>(userId, "user"));
        links.Setup(x => x.FindCompanyRoleIdsAsync(userId, company, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { roleId });
        links.Setup(x => x.FindBranchRoleIdsAsync(userId, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<Guid>());
        roles.Setup(x => x.FindByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) => ids.Contains(roleId) ? new[] { new RoleInfo<Guid>(roleId, "Accountant") } : Array.Empty<RoleInfo<Guid>>());
        access.Setup(x => x.HasScopeAccessAsync(userId, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        // No AllBranches access. Do not broaden a selected-branch member into a company-wide actor.
        var cache = new ScopedPermissionEvaluationCache(users.Object, roles.Object, links.Object, access.Object);
        var current = new CurrentOrganization(); var store = new Mock<IPermissionStore>();
        store.Setup(x => x.IsAssignedAsync("Read", "RC", ScopedPermissionKey.BuildRoleCompany("Accountant", company))).ReturnsAsync(true);
        var services = new ServiceCollection(); services.AddSingleton<IScopedPermissionEvaluation>(cache); services.AddSingleton<ICurrentOrganization>(current); services.AddSingleton(store.Object);
        using var root = services.BuildServiceProvider(); var resolver = new RoleCompanyPermissionValueResolver(root);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString("D"))], "test"));
        var context = new PermissionResolveContext(new PermissionDefinition { Name = "Read" }, principal);
        using (current.Change(company, branch)) Assert.Equal(PermissionStatus.Allow, await resolver.ResolveAsync(context));
        using (current.Change(company)) Assert.Equal(PermissionStatus.None, await resolver.ResolveAsync(context));
        using (current.Change(company, Guid.NewGuid())) Assert.Equal(PermissionStatus.None, await resolver.ResolveAsync(context));
        using (current.Change(company, branch))
            Assert.Equal(PermissionStatus.None, await new RoleCompanyBranchPermissionValueResolver(root).ResolveAsync(context));
        store.Verify(x => x.IsAssignedAsync("Read", "R", It.IsAny<string>()), Times.Never);
        store.Verify(x => x.IsAssignedAsync("Read", "RCB", It.IsAny<string>()), Times.AtLeastOnce);
    }
}
