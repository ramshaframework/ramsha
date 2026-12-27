using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Ramsha.Authorization;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Persistence;
using Ramsha.Organization.Persistence;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.Organization;
using Ramsha.Organization.Api;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Organization.Permissions;

namespace Ramsha.Tests;

public class ModuleDecouplingTests
{
    [Fact]
    public async Task Organization_permissions_uses_custom_finders_without_enabling_builtin_Identity()
    {
        var users = Mock.Of<IUserFinder<Guid>>();
        var roles = Mock.Of<IRoleFinder<Guid>>();
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton(users);
        builder.Services.AddSingleton(roles);
        builder.Services.AddRamsha(r => r.AddOrganization().AddPermissions().AddOrganizationPermissions());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        Assert.Same(users, services.GetRequiredService<IUserFinder<Guid>>());
        Assert.Same(roles, services.GetRequiredService<IRoleFinder<Guid>>());
        Assert.Null(services.GetService<RoleManager<RamshaIdentityRole>>());
        Assert.Empty(services.GetServices<IIdentityRoleDeletionHandler<Guid>>());
        Assert.IsType<OrganizationRoleAssignmentService>(services.GetRequiredService<IOrganizationRoleAssignmentService>());
        Assert.DoesNotContain(typeof(OrganizationPermissionsModule).Assembly.GetReferencedAssemblies(), r => r.Name!.StartsWith("Ramsha.Identity", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Integration_depends_only_on_contracts_not_application_services_APIs_contexts_or_middleware()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddOrganizationPermissions());
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IPermissionManagementAccess));
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IScopedPermissionEvaluation));
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IOrganizationRoleAssignmentService));
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IPermissionRepository));
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(IPermissionAuditRepository));
        Assert.DoesNotContain(builder.Services, d => d.ServiceType == typeof(PermissionsDbContext) || d.ServiceType == typeof(OrganizationDbContext));
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        Assert.Null(services.GetService<IEffectivePermissionsService>());
        Assert.Null(services.GetService<IPermissionTargetResolverService>());
        Assert.False(services.GetRequiredService<IOptions<OrganizationDataOptions>>().Value.Enabled);
        Assert.Null(services.GetService<Ramsha.Organization.AspNetCore.OrganizationHttpEnabled>());
        var parts = services.GetService<ApplicationPartManager>();
        if (parts is not null)
            Assert.DoesNotContain(parts.ApplicationParts, p => p.Name == typeof(CompaniesController).Assembly.GetName().Name || p.Name == typeof(Ramsha.Permissions.Api.PermissionsApiModule).Assembly.GetName().Name);
        Assert.Equal(typeof(OrganizationContractsModule).Assembly, typeof(IOrganizationScopeManagementAuthorizer).Assembly);
        Assert.Equal(OrganizationPermissions.RoleAssignments.Default, OrganizationPermissionNames.RoleAssignmentsDefault);
        Assert.Equal(OrganizationPermissions.RoleAssignments.Manage, OrganizationPermissionNames.RoleAssignmentsManage);
        foreach (var type in new[] { typeof(RoleCompanyPermissionValueResolver), typeof(RoleCompanyBranchPermissionValueResolver),
            typeof(UserCompanyPermissionValueResolver), typeof(UserCompanyBranchPermissionValueResolver) })
        {
            Assert.Single(builder.Services.Where(descriptor => descriptor.ServiceType == type));
            Assert.Single(builder.Services.Where(descriptor => descriptor.ServiceType == typeof(IPermissionValueResolver) && descriptor.ImplementationType == type));
        }
        Assert.DoesNotContain(typeof(OrganizationPermissionsModule).Assembly.GetReferencedAssemblies(), r =>
            r.Name is "Ramsha.Permissions" or "Ramsha.Organization" ||
            r.Name!.StartsWith("Ramsha.Permissions.", StringComparison.Ordinal) && r.Name is not "Ramsha.Permissions.Contracts" and not "Ramsha.Permissions.Shared" ||
            r.Name.StartsWith("Ramsha.Organization.", StringComparison.Ordinal) && r.Name != "Ramsha.Organization.Contracts");
        Assert.Equal(typeof(PermissionsApplicationModule), Assert.Single(typeof(PermissionsApplicationModule).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(RamshaModule)))));
        var context = new PermissionResolveContext(new PermissionDefinition { Name = "test:read" },
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D"))], "test")));
        Assert.Equal(PermissionStatus.None, await new UserCompanyPermissionValueResolver(services).ResolveAsync(context));
        Assert.Equal(PermissionStatus.None, await new RoleCompanyPermissionValueResolver(services).ResolveAsync(context));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Full_host_composition_preserves_workspace_and_integration_registrations_in_either_order(bool integrationFirst)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r =>
        {
            if (integrationFirst) r.AddOrganizationPermissions().AddOrganization().AddPermissions();
            else r.AddOrganization().AddPermissions().AddOrganizationPermissions();
        });
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        Assert.IsType<PermissionOrganizationManagementAuthorizer>(services.GetRequiredService<IOrganizationManagementAuthorizer>());
        Assert.IsType<PermissionManagementAuthorizer>(services.GetRequiredService<IPermissionManagementAuthorizer>());
        Assert.IsType<RequestScopedPermissionStore>(services.GetRequiredService<IPermissionStore>());
        Assert.IsType<AuditedPermissionsService>(services.GetRequiredService<IPermissionsService>());
        Assert.Single(services.GetServices<IOrganizationRoleAssignmentPolicy>());
        Assert.Single(services.GetServices<IPermissionEvaluationCacheInvalidator>());
        Assert.IsType<OrganizationRoleAssignmentReader>(services.GetRequiredService<IScopedRoleAssignmentReader>());
    }

    [Fact]
    public async Task Organization_contracts_does_not_activate_Common_Domain_services()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddModule<OrganizationContractsModule>());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        Assert.Null(scope.ServiceProvider.GetService<ICurrentOrganization>());
        Assert.Null(scope.ServiceProvider.GetService<IUserFinder<Guid>>());
        Assert.DoesNotContain(typeof(OrganizationContractsModule).Assembly.GetReferencedAssemblies(), r => r.Name == "Ramsha.Common.Domain");
        Assert.Equal(typeof(RamshaModule).Assembly, typeof(OrganizationScopeCompanyInfo).Assembly);
    }

    [Fact]
    public async Task Base_Organization_registers_role_assignment_management_without_Identity_or_workspace()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddOrganization());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        Assert.IsType<OrganizationRoleAssignmentService>(scope.ServiceProvider.GetRequiredService<IOrganizationRoleAssignmentService>());
        Assert.Null(scope.ServiceProvider.GetService<RoleManager<RamshaIdentityRole>>());
        Assert.Empty(scope.ServiceProvider.GetServices<IIdentityRoleDeletionHandler<Guid>>());
        Assert.Null(scope.ServiceProvider.GetService<IPermissionManagementAccess>());
        Assert.Equal(typeof(CompaniesController).Assembly, typeof(OrganizationRoleAssignmentsController).Assembly);
    }

    [Fact]
    public async Task Role_assignment_controller_uses_the_registered_service_with_exact_target_and_cancellation()
    {
        var user = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource(); var token = cancellation.Token;
        var service = new Mock<IOrganizationRoleAssignmentService>(MockBehavior.Strict);
        service.Setup(x => x.GetAsync(user, company, branch, token)).ReturnsAsync(Array.Empty<OrganizationRoleAssignmentDto>());
        var controller = new OrganizationRoleAssignmentsController(service.Object);
        Assert.Empty(await controller.Get(user, company, branch, token));
        service.VerifyAll();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Organization_installs_its_scoped_reader_in_either_workspace_registration_order(bool workspaceFirst)
    {
        var builder = WebApplication.CreateBuilder();
        // Simulate a host that registered framework defaults before enabling modules.
        builder.Services.AddCommonDomainServices();
        builder.Services.AddRamsha(r =>
        {
            if (workspaceFirst) r.AddPermissions().AddOrganization();
            else r.AddOrganization().AddPermissions();
        });
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        Assert.IsType<OrganizationRoleAssignmentReader>(scope.ServiceProvider.GetRequiredService<IScopedRoleAssignmentReader>());
        Assert.Single(scope.ServiceProvider.GetServices<IScopedRoleAssignmentReader>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Explicit_scoped_readers_win_before_or_after_Organization_registration(bool before)
    {
        var reader = Mock.Of<IScopedRoleAssignmentReader>();
        var builder = WebApplication.CreateBuilder();
        if (before) builder.Services.AddSingleton(reader);
        builder.Services.AddRamsha(r => r.AddOrganizationPermissions());
        if (!before) builder.Services.AddSingleton(reader);
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        Assert.Same(reader, scope.ServiceProvider.GetRequiredService<IScopedRoleAssignmentReader>());
    }

    [Fact]
    public async Task Target_resolution_uses_replaced_workspace_access_and_target_authorization_contracts()
    {
        var actorId = Guid.NewGuid(); var targetId = Guid.NewGuid();
        var actor = new ClaimsPrincipal(new ClaimsIdentity([], "test"));
        var reads = new Mock<IPermissionManagementAccess>(MockBehavior.Strict);
        reads.Setup(x => x.RequireAuthenticatedActiveActorAsync(default)).ReturnsAsync((actor, actorId));
        reads.Setup(x => x.EvaluateActorCapabilitiesAsync(actor, actorId, default))
            .ReturnsAsync(new ActorPermissionCapabilities(actorId, false, true, true, ["U"]));
        var users = new Mock<IUserFinder<Guid>>(MockBehavior.Strict);
        users.Setup(x => x.FindAsync(targetId, default)).ReturnsAsync(new UserInfo<Guid>(targetId, "target"));
        var writes = new Mock<IPermissionManagementAuthorizer>(MockBehavior.Strict);
        writes.Setup(x => x.AuthorizeAsync(new PermissionManagementResource(PermissionManagementOperation.ReadAssignments, "U", targetId.ToString("D"), null), default))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        var builder = WebApplication.CreateBuilder();
        // Registered before module activation: the optional workspace must retain this replacement.
        builder.Services.AddSingleton(reads.Object);
        builder.Services.AddSingleton(users.Object);
        builder.Services.AddRamsha(r => r.AddPermissions());
        // Mutation/target authorization remains independently replaceable after activation.
        builder.Services.AddSingleton(writes.Object);
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        Assert.Same(reads.Object, scope.ServiceProvider.GetRequiredService<IPermissionManagementAccess>());
        await Assert.ThrowsAsync<RamshaErrorException>(() => scope.ServiceProvider.GetRequiredService<IPermissionTargetResolverService>()
            .ResolveAsync(new() { ProviderName = "U", UserId = targetId }));
        reads.VerifyAll(); users.VerifyAll(); writes.VerifyAll();
        foreach (var type in new[] { typeof(EffectivePermissionsService), typeof(PermissionTargetResolverService), typeof(PermissionAuditQueryService) })
            Assert.DoesNotContain(type.GetConstructors().Single().GetParameters(), p => p.ParameterType == typeof(PermissionManagementAuthorizer));
    }
}
