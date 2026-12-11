using Ramsha.Organization.Shared;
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
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actorId.ToString("D"))], "test"));
        var workspace = new Mock<IPermissionWorkspaceAccess>(MockBehavior.Strict);
        workspace.Setup(x => x.RequireAuthenticatedActiveActorAsync(It.IsAny<CancellationToken>())).ReturnsAsync((actor, actorId));
        workspace.Setup(x => x.EvaluateActorCapabilitiesAsync(actor, actorId, It.IsAny<CancellationToken>())).ReturnsAsync(new ActorPermissionCapabilities(actorId, false, false, true, []));
        workspace.Setup(x => x.CanReadScopeAsync(actor, actorId, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var principal = new Mock<IPrincipalAccessor>();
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
        workspace.Verify(x => x.RequireAuthenticatedActiveActorAsync(It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Assignment_policy_separates_actor_reads_from_write_guard_and_preserves_exact_arguments(bool branchScoped, bool denied)
    {
        var actorId = Guid.NewGuid(); var target = Guid.NewGuid(); var roleId = Guid.NewGuid(); var company = Guid.NewGuid();
        Guid? branch = branchScoped ? Guid.NewGuid() : null;
        using var cancellation = new CancellationTokenSource(); var token = cancellation.Token;
        var actor = new ClaimsPrincipal(new ClaimsIdentity([], "test"));
        var reads = new Mock<IPermissionWorkspaceAccess>(MockBehavior.Strict);
        reads.Setup(x => x.RequireAuthenticatedActiveActorAsync(token)).ReturnsAsync((actor, actorId));
        var roles = new Mock<IRoleFinder<Guid>>(MockBehavior.Strict);
        roles.Setup(x => x.FindAsync(roleId, token)).ReturnsAsync(new RoleInfo<Guid>(roleId, "Exact:دور|Name"));
        var writes = new Mock<IScopedRoleAssignmentAuthorizer>(MockBehavior.Strict);
        var call = writes.Setup(x => x.AuthorizeWriteAsync(actorId, target, roleId, "Exact:دور|Name", company, branch, true, token));
        if (denied) call.ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        else call.Returns(Task.CompletedTask);
        var audit = new Mock<IPermissionAuditWriter>(MockBehavior.Strict);
        var preloader = new Mock<IPermissionBatchPreloader>(MockBehavior.Strict);
        var evaluation = new Mock<IPermissionEvaluationCacheInvalidator>(MockBehavior.Strict);
        var policy = new PermissionRoleAssignmentPolicy(writes.Object, reads.Object, roles.Object, audit.Object, preloader.Object, evaluation.Object);
        if (denied)
        {
            var error = await Assert.ThrowsAsync<RamshaErrorException>(() => policy.AuthorizeWriteAsync(target, roleId, company, branch, true, token));
            Assert.Equal(RamshaResultStatus.Forbidden, error.Status);
        }
        else await policy.AuthorizeWriteAsync(target, roleId, company, branch, true, token);
        reads.VerifyAll(); roles.VerifyAll(); writes.VerifyAll();
        audit.VerifyNoOtherCalls(); preloader.VerifyNoOtherCalls(); evaluation.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Discovering_optional_resolvers_does_not_activate_organization_providers_in_permissions()
    {
        _ = typeof(UserCompanyPermissionValueResolver).Assembly;
        var builder = WebApplication.CreateBuilder();
        builder.Host.UseDefaultServiceProvider(o => { o.ValidateOnBuild = true; o.ValidateScopes = true; });
        // Other tests load the Translations store into the process-wide discovery
        // catalog. Supply its repository double without enabling that unrelated module,
        // so ValidateOnBuild still validates every Permissions/Organization descriptor.
        builder.Services.AddSingleton(Mock.Of<Ramsha.Translations.Domain.ITranslationRepository>());
        builder.Services.AddRamsha(r => r.AddPermissions());
        Assert.Contains(builder.Services, d => d.ServiceType == typeof(IScopedPermissionEvaluation));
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
    public async Task Shared_assignment_reader_separates_company_and_branch_memberships()
    {
        var user = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var companyRole = Guid.NewGuid(); var branchRole = Guid.NewGuid();
        var disabled = new RoleCompanyAssignment(user, Guid.NewGuid(), company); disabled.Update(false, null);
        var companies = new List<RoleCompanyAssignment> { new(user, companyRole, company), disabled,
            new(user, Guid.NewGuid(), company, DateTimeOffset.UtcNow.AddDays(-1)) };
        var branches = new List<RoleBranchAssignment> { new(user, branchRole, company, branch), new(user, Guid.NewGuid(), company, Guid.NewGuid()) };
        var reader = new OrganizationRoleAssignmentReader(ReadRepository(companies).Object, ReadRepository(branches).Object);
        Assert.Equal(new[] { companyRole }, await reader.FindCompanyRoleIdsAsync(user, company));
        Assert.Equal(new[] { branchRole }, await reader.FindBranchRoleIdsAsync(user, company, branch));
        Assert.Empty(await reader.FindBranchRoleIdsAsync(user, company, Guid.Empty));
        Assert.Empty(await reader.FindCompanyRoleIdsAsync(Guid.Empty, company));
        branches[0].Update(false, null); Assert.Empty(await reader.FindBranchRoleIdsAsync(user, company, branch));
    }
}
