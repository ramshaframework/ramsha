using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Identity.Api;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Shared;
using Ramsha.Organization.Api;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;
using Ramsha.Permissions.Api;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Shared;
using Ramsha.Translations.Api;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Shared;

namespace Ramsha.Tests;

public sealed class BuiltInModulePermissionTests
{
    private static WebApplicationBuilder Builder()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddModule<IdentityContractsModule>().AddModule<TranslationsContractsModule>()
            .AddModule<SettingsManagementContractsModule>().AddModule<OrganizationContractsModule>().AddModule<PermissionsContractsModule>());
        builder.Services.AddAuthorization();
        return builder;
    }

    [Fact]
    public async Task Contracts_alone_register_every_builtin_permission_once_with_no_application_dependency()
    {
        await using var app = Builder().Build();
        var options = app.Services.GetRequiredService<IOptions<RamshaPermissionOptions>>().Value;
        foreach (var type in new[] { typeof(IdentityPermissionDefinitionProvider), typeof(TranslationsPermissionDefinitionProvider),
            typeof(SettingsManagementPermissionDefinitionProvider), typeof(OrganizationPermissionDefinitionProvider), typeof(PermissionManagementDefinitionProvider) })
        {
            Assert.Single(options.DefinitionProviders.Where(t => t == type));
            Assert.EndsWith(".Contracts", type.Assembly.GetName().Name);
            Assert.DoesNotContain(type.Assembly.GetReferencedAssemblies(), a => a.Name!.EndsWith(".Application"));
        }
        var definitions = app.Services.GetRequiredService<IPermissionDefinitionManager>();
        var all = await definitions.GetPermissionsAsync();
        Assert.Equal(all.Count, all.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
        // SettingsManagementPermissions.ManageGlobal is registered only by the opt-in
        // OrganizationSettingsPermissionDefinitionProvider (with provider ["U"]).
        Assert.DoesNotContain(all, p => p.Name == SettingsManagementPermissions.ManageGlobal);
        foreach (var type in new[] { typeof(IdentityPermissions), typeof(TranslationsPermissions), typeof(SettingsManagementPermissions),
            typeof(OrganizationPermissions), typeof(PermissionManagementPermissions) })
        {
            Assert.EndsWith(".Shared", type.Assembly.GetName().Name);
            foreach (var name in ModulePermissionTestPolicies.Names(type))
            {
                if (name == SettingsManagementPermissions.ManageGlobal) continue;
                var permission = Assert.Single(all.Where(p => p.Name == name));
                Assert.NotNull(permission.LocalizableDisplayName);
                var policy = await app.Services.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(name);
                Assert.NotNull(policy);
                Assert.Contains(policy.Requirements, r => r is PermissionAuthorizationRequirement req && req.Permission == name);
            }
        }
        foreach (var name in ModulePermissionTestPolicies.Names(typeof(IdentityPermissions))
            .Concat(ModulePermissionTestPolicies.Names(typeof(TranslationsPermissions)))
            .Concat(ModulePermissionTestPolicies.Names(typeof(SettingsManagementPermissions)))
            .Where(name => name != SettingsManagementPermissions.ManageGlobal))
            Assert.Equal(new[] { "U", "R" }, all.Single(p => p.Name == name).Providers);
    }

    [Fact]
    public async Task Repeated_contract_registrations_keep_builtin_permission_providers_once()
    {
        var builder = WebApplication.CreateBuilder();
        var first = builder.Services.AddRamsha(r => r.AddModule<IdentityContractsModule>().AddModule<TranslationsContractsModule>());
        var second = await builder.Services.AddRamshaAsync(r => r.AddModule<SettingsManagementContractsModule>()
            .AddModule<OrganizationContractsModule>().AddModule<PermissionsContractsModule>().AddModule<IdentityContractsModule>());
        Assert.Same(first, second);
        await using var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptions<RamshaPermissionOptions>>().Value;
        foreach (var type in new[] { typeof(IdentityPermissionDefinitionProvider), typeof(TranslationsPermissionDefinitionProvider),
            typeof(SettingsManagementPermissionDefinitionProvider), typeof(OrganizationPermissionDefinitionProvider), typeof(PermissionManagementDefinitionProvider) })
        {
            Assert.Single(options.DefinitionProviders.Where(provider => provider == type));
            Assert.Single(builder.Services.Where(descriptor => descriptor.ServiceType == type));
            Assert.Single(builder.Services.Where(descriptor => descriptor.ServiceType == typeof(IPermissionDefinitionProvider) && descriptor.ImplementationType == type));
        }
        Assert.Equal(second.Modules.Count, second.Modules.Select(module => module.Type).Distinct().Count());
        var definitions = await app.Services.GetRequiredService<IPermissionDefinitionManager>().GetPermissionsAsync();
        Assert.Contains(definitions, permission => permission.Name == IdentityPermissions.Users.Default);
        Assert.Contains(definitions, permission => permission.Name == TranslationsPermissions.Texts.Default);
    }

    [Fact]
    public void All_identity_translation_and_organization_management_actions_declare_defined_permission_names()
    {
        var names = new[] { typeof(IdentityPermissions), typeof(TranslationsPermissions), typeof(OrganizationPermissions) }
            .SelectMany(ModulePermissionTestPolicies.Names).ToHashSet(StringComparer.Ordinal);
        var controllers = new[] { typeof(RamshaIdentityUserController<,,,>), typeof(RamshaIdentityRoleController<,,,>),
            typeof(LanguagesController), typeof(TranslationsController), typeof(CompaniesController), typeof(CompanyGroupsController),
            typeof(OrganizationAccessController), typeof(OrganizationRoleAssignmentsController),
            typeof(CompanyMembershipsController), typeof(CompanyRolesController) };
        foreach (var controller in controllers)
            foreach (var method in controller.GetMethods().Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any()))
            {
                var policies = method.GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Policy).ToArray();
                Assert.Single(policies); Assert.Contains(policies.Single()!, names);
            }
        // Current-user bootstrap routes must not demand management capabilities.
        Assert.Empty(typeof(MyOrganizationAccessController).GetMethods().SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>()));
        foreach (var method in typeof(PermissionsController).GetMethods().Where(m => m.Name.StartsWith("GetEffective")))
            Assert.Null(method.GetCustomAttribute<PermissionManagementAuthorizeAttribute>());
        foreach (var method in typeof(PermissionsController).GetMethods().Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any() && !m.Name.StartsWith("GetEffective")))
            Assert.NotNull(method.GetCustomAttribute<PermissionManagementAuthorizeAttribute>());
        var permissionControllers = typeof(PermissionsController).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(Ramsha.AspNetCore.Mvc.RamshaApiController).IsAssignableFrom(t)).ToHashSet();
        Assert.Equal(2, permissionControllers.Count);
        Assert.Contains(typeof(PermissionsController), permissionControllers);
        Assert.Contains(typeof(PermissionAuditLogsController), permissionControllers);
        Assert.Null(typeof(PermissionsController).GetMethod("GetAuditLogs"));
        Assert.Empty(typeof(PermissionAuditLogsController).GetCustomAttributes<RouteAttribute>(inherit: false));
        Assert.Equal(new[] { typeof(IPermissionsService), typeof(IEffectivePermissionsService), typeof(IPermissionTargetResolverService) },
            typeof(PermissionsController).GetConstructors().Single().GetParameters().Select(p => p.ParameterType));
        Assert.Equal(typeof(IPermissionAuditQueryService), typeof(PermissionAuditLogsController).GetConstructors().Single().GetParameters().Single().ParameterType);
        Assert.Equal(PermissionManagementOperation.ReadCatalog,
            typeof(PermissionAuditLogsController).GetMethod("GetAuditLogs")!.GetCustomAttribute<PermissionManagementAuthorizeAttribute>()!.Operation);
        Assert.Single(typeof(PermissionManagementAuthorizer).Assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract && typeof(IPermissionManagementAuthorizer).IsAssignableFrom(t)));
    }

    [Fact]
    public void All_organization_controllers_disable_response_caching()
    {
        foreach (var controller in new[] { typeof(CompaniesController), typeof(CompanyGroupsController), typeof(OrganizationAccessController),
            typeof(MyOrganizationAccessController), typeof(OrganizationRoleAssignmentsController),
            typeof(CompanyMembershipsController), typeof(CompanyRolesController) })
        {
            var cache = controller.GetCustomAttribute<ResponseCacheAttribute>();
            Assert.NotNull(cache); Assert.True(cache.NoStore); Assert.Equal(ResponseCacheLocation.None, cache.Location);
        }
    }

    [Fact]
    public async Task Real_permission_policies_enforce_401_403_and_independent_read_write_grants()
    {
        var builder = WebApplication.CreateBuilder(); builder.WebHost.UseTestServer();
        builder.Services.AddRamsha(r => r.AddModule<TranslationsApiModule>());
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("test", _ => { });
        var grants = new HashSet<string>(StringComparer.Ordinal);
        var store = new Mock<IPermissionStore>();
        store.Setup(s => s.IsAssignedAsync(It.IsAny<string>(), "U", "manager"))
            .ReturnsAsync((string name, string _, string _) => grants.Contains(name));
        builder.Services.AddSingleton(store.Object);
        var service = new Mock<ITranslationsService>(MockBehavior.Strict);
        service.Setup(s => s.GetAllResources()).ReturnsAsync(new SuccessResult<IReadOnlyList<LocalizationResourceDto>>([]));
        service.Setup(s => s.SetAsync("hello", "Hello", "App", "en"))
            .ReturnsAsync(new SuccessResult<TranslationDto?>(new("hello", "Hello", "App", "en")));
        builder.Services.AddSingleton(service.Object);
        await using var app = builder.Build(); app.UseAuthentication(); app.UseAuthorization(); app.MapControllers(); await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/translations/resources")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-User", "manager"); // Legacy management claim alone grants nothing.
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/translations/resources")).StatusCode);
        service.Verify(s => s.GetAllResources(), Times.Never);
        grants.Add(TranslationsPermissions.Texts.Default);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/translations/resources")).StatusCode);
        const string write = "/api/translations?key=hello&value=Hello&resourceName=App&culture=en";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync(write, null)).StatusCode);
        grants.Clear(); grants.Add(TranslationsPermissions.Texts.Update);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsync(write, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/translations/resources")).StatusCode);
    }
    [Fact]
    public async Task Settings_authorizes_exact_operation_permissions_and_preserves_own_user_self_service()
    {
        var builder = Builder();
        var grants = new HashSet<string>(StringComparer.Ordinal);
        var store = new Mock<IPermissionStore>();
        store.Setup(s => s.IsAssignedAsync(It.IsAny<string>(), "U", "manager"))
            .ReturnsAsync((string name, string _, string _) => grants.Contains(name));
        builder.Services.AddSingleton(store.Object);
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        var actor = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "manager")], "test"));
        var principal = new Mock<Ramsha.Security.Claims.IPrincipalAccessor>(); principal.SetupGet(p => p.Principal).Returns(actor);
        var user = new Mock<Ramsha.Security.Users.ICurrentUser>(); user.SetupGet(u => u.Id).Returns("manager");
        var authorizer = new Ramsha.SettingsManagement.Application.SettingManagementAuthorizer(principal.Object, user.Object,
            scope.ServiceProvider.GetRequiredService<IAuthorizationService>());
        foreach (var (operation, permission) in new[] { (SettingManagementOperation.Read, SettingsManagementPermissions.Default),
            (SettingManagementOperation.Write, SettingsManagementPermissions.Update), (SettingManagementOperation.Reset, SettingsManagementPermissions.Reset) })
        {
            grants.Clear();
            Assert.Equal(403, (int)(await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(new(operation, "G", "")))).Status);
            grants.Add(permission);
            Assert.True((await authorizer.AuthorizeAsync(new(operation, "G", ""))).IsPrivileged);
            grants.Clear();
            Assert.False((await authorizer.AuthorizeAsync(new(operation, "U", "manager", "Theme", IsUserEditable: true))).IsPrivileged);
            Assert.Equal(403, (int)(await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(new(operation, "U", "other", "Theme", IsUserEditable: true)))).Status);
            Assert.Equal(403, (int)(await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(new(operation, "U", "manager", "Secret", IsSecret: true, IsUserEditable: true)))).Status);
        }
    }

    [Fact]
    public async Task Permission_endpoint_gate_passes_exact_target_and_changes_to_the_single_authorizer()
    {
        var expected = new PermissionManagementResource(PermissionManagementOperation.UpdateAssignments, "UC", "target-company", [new("sales:read", true)]);
        var authorizer = new Mock<IPermissionManagementAuthorizer>(MockBehavior.Strict);
        authorizer.Setup(a => a.AuthorizeAsync(It.Is<PermissionManagementResource>(r => r.Operation == expected.Operation
            && r.ProviderName == expected.ProviderName && r.ProviderKey == expected.ProviderKey && r.Changes!.SequenceEqual(expected.Changes!)),
            It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        using var services = new ServiceCollection().AddSingleton(authorizer.Object).BuildServiceProvider();
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = services,
            User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([], "test")) };
        http.Request.Method = "PUT";
        var action = new ActionContext(http, new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
        var arguments = new Dictionary<string, object?> { ["request"] = new UpdatePermissionsRequest("UC", "target-company", [new("sales:read", true)]) };
        var context = new Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext(action, [], arguments, new object());
        var reachedAction = false;
        await new PermissionManagementAuthorizeAttribute(PermissionManagementOperation.UpdateAssignments).OnActionExecutionAsync(context, () =>
        {
            reachedAction = true;
            return Task.FromResult(new Microsoft.AspNetCore.Mvc.Filters.ActionExecutedContext(action, [], context.Controller));
        });
        Assert.True(reachedAction); authorizer.VerifyAll();
    }
}
