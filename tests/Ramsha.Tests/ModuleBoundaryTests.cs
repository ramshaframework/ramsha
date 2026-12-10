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
    public async Task Discovering_optional_resolvers_does_not_register_workspace_dependencies_in_plain_permissions()
    {
        _ = typeof(UserCompanyPermissionValueResolver).Assembly;
        var builder = WebApplication.CreateBuilder();
        builder.Host.UseDefaultServiceProvider(o => { o.ValidateOnBuild = true; o.ValidateScopes = true; });
        builder.Services.AddRamsha(r => r.AddPermissions());
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(ScopedPermissionEvaluationCache));
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IPermissionIdentityDirectory));
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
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
