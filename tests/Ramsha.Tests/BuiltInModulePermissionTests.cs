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
        foreach (var type in new[] { typeof(IdentityPermissions), typeof(TranslationsPermissions), typeof(SettingsManagementPermissions),
            typeof(OrganizationPermissions), typeof(PermissionManagementPermissions) })
        {
            Assert.EndsWith(".Shared", type.Assembly.GetName().Name);
            foreach (var name in ModulePermissionTestPolicies.Names(type))
            {
                var permission = Assert.Single(all.Where(p => p.Name == name));
                Assert.NotNull(permission.LocalizableDisplayName);
                var policy = await app.Services.GetRequiredService<IAuthorizationPolicyProvider>().GetPolicyAsync(name);
                Assert.NotNull(policy);
                Assert.Contains(policy.Requirements, r => r is PermissionAuthorizationRequirement req && req.Permission == name);
            }
        }
        foreach (var name in ModulePermissionTestPolicies.Names(typeof(IdentityPermissions))
            .Concat(ModulePermissionTestPolicies.Names(typeof(TranslationsPermissions)))
            .Concat(ModulePermissionTestPolicies.Names(typeof(SettingsManagementPermissions))))
            Assert.Equal(new[] { "U", "R" }, all.Single(p => p.Name == name).Providers);
    }

    [Fact]
    public void All_identity_translation_and_organization_management_actions_declare_defined_permission_names()
    {
        var names = new[] { typeof(IdentityPermissions), typeof(TranslationsPermissions), typeof(OrganizationPermissions) }
            .SelectMany(ModulePermissionTestPolicies.Names).ToHashSet(StringComparer.Ordinal);
        var controllers = new[] { typeof(RamshaIdentityUserController<,,,>), typeof(RamshaIdentityRoleController<,,,>),
            typeof(LanguagesController), typeof(TranslationsController), typeof(CompaniesController), typeof(CompanyGroupsController),
            typeof(OrganizationAccessController), typeof(OrganizationRoleAssignmentsController) };
        foreach (var controller in controllers)
            foreach (var method in controller.GetMethods().Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any()))
            {
                var policies = method.GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Policy).ToArray();
                Assert.Single(policies); Assert.Contains(policies.Single()!, names);
            }
        // Current-user bootstrap routes must not demand management capabilities.
        Assert.Empty(typeof(MyOrganizationAccessController).GetMethods().SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>()));
        foreach (var method in typeof(PermissionManagementController).GetMethods().Where(m => m.Name.StartsWith("GetEffective")))
            Assert.Null(method.GetCustomAttribute<PermissionManagementAuthorizeAttribute>());
        foreach (var method in typeof(PermissionsController).GetMethods().Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any()))
            Assert.NotNull(method.GetCustomAttribute<PermissionManagementAuthorizeAttribute>());
        Assert.Single(typeof(PermissionManagementAuthorizer).Assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract && typeof(IPermissionManagementAuthorizer).IsAssignableFrom(t)));
    }

    [Fact]
    public async Task Real_permission_policies_enforce_401_403_and_independent_read_write_grants()
    {
        var builder = WebApplication.CreateBuilder(); builder.WebHost.UseTestServer();
        builder.Services.AddRamsha(r => r.AddModule<TranslationsApiModule>());
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TranslationAuthorizationTests.TestAuthentication>("test", _ => { });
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
}
