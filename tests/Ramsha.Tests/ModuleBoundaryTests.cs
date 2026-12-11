using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.Security.Claims;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ramsha.Authorization;
using Ramsha.Identity.Domain;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Identity;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Organization;

namespace Ramsha.Tests;

public class ModuleBoundaryTests
{
    [Fact]
    public void Core_modules_do_not_reference_each_other_or_optional_bridges()
    {
        var assemblies = new[]
        {
            typeof(IdentityDomainModule).Assembly,
            typeof(OrganizationDomainModule).Assembly, typeof(OrganizationApplicationModule).Assembly,
            typeof(PermissionsDomainModule).Assembly, typeof(PermissionsApplicationModule).Assembly
        };
        foreach (var assembly in assemblies)
        {
            var family = assembly.GetName().Name!.Split('.')[1];
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference =>
                new[] { "Identity", "Organization", "Permissions" }.Where(x => x != family)
                    .Any(other => reference.Name!.StartsWith("Ramsha." + other, StringComparison.Ordinal)));
        }
        Assert.Same(typeof(OrganizationApplicationModule).Assembly, typeof(OrganizationRoleAssignmentService).Assembly);
        Assert.Same(typeof(OrganizationPermissionsModule).Assembly, typeof(UserCompanyPermissionValueResolver).Assembly);
        Assert.Same(typeof(OrganizationPermissionsModule).Assembly, typeof(UserCompanyBranchPermissionValueResolver).Assembly);
        Assert.DoesNotContain(typeof(PermissionOrganizationManagementAuthorizer).GetConstructors().Single().GetParameters(),
            p => p.ParameterType == typeof(WorkspacePermissionManagementAuthorizer));
    }

    [Fact]
    public async Task Organization_adapter_accepts_contract_replacement_and_restores_the_callers_scope()
    {
        var actorId = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var workspace = new Mock<IScopedRoleAssignmentAuthorizer>(MockBehavior.Strict);
        workspace.Setup(x => x.GetCurrentActorAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new ScopedRoleAssignmentActor(actorId, "actor"));
        workspace.Setup(x => x.EvaluateCapabilitiesAsync(actorId, It.IsAny<CancellationToken>())).ReturnsAsync(new ScopedRoleAssignmentCapabilities(false, true));
        workspace.Setup(x => x.CanReadScopeAsync(actorId, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var principal = new Mock<IPrincipalAccessor>();
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actorId.ToString("D"))], "test"));
        principal.SetupGet(x => x.Principal).Returns(actor);
        var access = new Mock<IOrganizationScopeAccessValidator>();
        access.Setup(x => x.HasScopeAccessAsync(actorId, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var checker = new Mock<IPermissionChecker>(); var current = new CurrentOrganization();
        var options = new PermissionManagementOptions { PermissionName = "custom:permissions" };
        checker.Setup(x => x.IsAssignedAsync(actor, options.ManageRoleAssignmentsPermissionName)).Returns(() =>
        {
            Assert.Equal(company, current.CompanyId); Assert.Equal(branch, current.BranchId);
            return Task.FromResult(true);
        });
        var adapter = new PermissionOrganizationManagementAuthorizer(workspace.Object, principal.Object, checker.Object, current, access.Object, Options.Create(options));
        using (current.Change(Guid.NewGuid()))
        {
            var original = current.CompanyId;
            await adapter.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Manage, company, branch);
            Assert.Equal(original, current.CompanyId); Assert.Null(current.BranchId);
        }
        await adapter.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Default, company, branch);
        await Assert.ThrowsAsync<RamshaErrorException>(() => adapter.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Manage, company, Guid.NewGuid()));
        await Assert.ThrowsAsync<RamshaErrorException>(() => adapter.AuthorizeAsync(OrganizationPermissions.Access.ManageGlobal));
        workspace.Verify(x => x.GetCurrentActorAsync(It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact]
    public async Task Discovering_optional_resolvers_does_not_register_workspace_dependencies_in_plain_permissions()
    {
        _ = typeof(UserCompanyPermissionValueResolver).Assembly;
        var builder = WebApplication.CreateBuilder();
        builder.Host.UseDefaultServiceProvider(o => { o.ValidateOnBuild = true; o.ValidateScopes = true; });
        // Other tests load the Translations store into the process-wide discovery
        // catalog. Supply its repository double without enabling that unrelated module,
        // so ValidateOnBuild still validates every Permissions/Organization descriptor.
        builder.Services.AddSingleton(Mock.Of<Ramsha.Translations.Domain.ITranslationRepository>());
        builder.Services.AddRamsha(r => r.AddPermissions());
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(ScopedPermissionEvaluationCache));
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        Assert.IsType<DefaultUserFinder<Guid>>(scope.ServiceProvider.GetRequiredService<IUserFinder<Guid>>());
        Assert.IsType<DefaultRoleFinder<Guid>>(scope.ServiceProvider.GetRequiredService<IRoleFinder<Guid>>());
        var providers = scope.ServiceProvider.GetRequiredService<PermissionProviderResolversManager>().PermissionResolvers;
        Assert.Equal(new[] { "U", "R" }, providers.Select(x => x.GetProviderName()));
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D"))], "test"));
        var context = new PermissionResolveContext(new PermissionDefinition { Name = "test" }, actor);
        Assert.Equal(PermissionStatus.None, await new UserCompanyPermissionValueResolver(scope.ServiceProvider).ResolveAsync(context));
        Assert.Equal(PermissionStatus.None, await new UserCompanyBranchPermissionValueResolver(scope.ServiceProvider).ResolveAsync(context));
    }
}

public partial class OrganizationTests
{
    [Fact]
    public async Task Shared_assignment_reader_enforces_scope_expiry_liveness_and_distinct_roles()
    {
        var user = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var companyRole = Guid.NewGuid(); var branchRole = Guid.NewGuid();
        var disabled = new OrganizationRoleAssignment(user, Guid.NewGuid(), company); disabled.Update(false, null);
        var rows = new List<OrganizationRoleAssignment>
        {
            new(user, companyRole, company), new(user, companyRole, company, branch),
            new(user, branchRole, company, branch), new(user, Guid.NewGuid(), company, Guid.NewGuid()),
            new(user, Guid.NewGuid(), company, null, DateTimeOffset.UtcNow.AddDays(-1)), disabled,
            new(Guid.NewGuid(), Guid.NewGuid(), company), new(user, Guid.NewGuid(), Guid.NewGuid())
        };
        var reader = new OrganizationRoleAssignmentReader(ReadRepository(rows).Object);
        Assert.Equal(new[] { companyRole }, await reader.FindEffectiveRoleIdsAsync(user, company, null));
        Assert.Equal(new[] { companyRole, branchRole }.Order(), (await reader.FindEffectiveRoleIdsAsync(user, company, branch)).Order());
        Assert.True(await reader.HasActiveRoleAssignmentAsync(user, branchRole));
        Assert.False(await reader.HasActiveRoleAssignmentAsync(user, disabled.RoleId));
        Assert.False(await reader.HasActiveRoleAssignmentAsync(user, rows[4].RoleId));
        Assert.Empty(await reader.FindEffectiveRoleIdsAsync(user, company, Guid.Empty));
        Assert.Empty(await reader.FindEffectiveRoleIdsAsync(Guid.Empty, company, null));
        rows[0].Update(false, null); rows[1].Update(false, null);
        Assert.Equal(new[] { branchRole }, await reader.FindEffectiveRoleIdsAsync(user, company, branch));
    }
}
