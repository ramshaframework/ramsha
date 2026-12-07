using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Security.Claims;

namespace Ramsha.Tests;

public class PermissionEditorTests
{
    [Fact]
    public async Task Editor_returns_explicit_hierarchy_direct_grants_and_provider_eligibility_without_mutation()
    {
        var catalog = new PermissionGroupDefinition { Name = "sales", DisplayName = "Sales", Description = "Sales help" };
        var builder = new PermissionGroupBuilder(catalog);
        builder.Permission("invoices").DisplayName("Invoices").Children(children =>
            children.Permission("create").Description("Create invoice").WithProviders(["R"]));
        var parent = Assert.Single(catalog.Permissions);
        var child = Assert.Single(parent.Children);
        var definitions = new Mock<IPermissionDefinitionManager>();
        definitions.Setup(d => d.GetGroupsAsync()).ReturnsAsync([catalog]);
        definitions.Setup(d => d.GetPermissionsAsync()).ReturnsAsync([parent, child]);
        var manager = new Mock<IPermissionManager>();
        manager.Setup(m => m.GetAllAsync("U", "alice")).ReturnsAsync([new("create", true), new("invoices", false)]);
        using var services = Services(manager.Object, definitions.Object);
        var app = services.GetRequiredService<PermissionsService>();
        var providers = await app.GetProvidersAsync();
        Assert.Equal(1, providers.Single(p => p.Name == "U").PermissionCount);
        Assert.Equal(2, providers.Single(p => p.Name == "R").PermissionCount);
        var editor = await app.GetEditorAsync("U", "alice");
        Assert.Equal("U", editor.ProviderName); Assert.Equal("alice", editor.ProviderKey);
        var group = Assert.Single(editor.Groups); Assert.Equal("Sales help", group.Description);
        var item = Assert.Single(group.Permissions);
        Assert.Equal("invoices", item.Name); Assert.False(item.IsGranted); Assert.True(item.IsAllowed);
        var childItem = Assert.Single(item.Children);
        Assert.Equal("create", childItem.Name); Assert.True(childItem.IsGranted); Assert.False(childItem.IsAllowed);
        Assert.Equal("Create invoice", childItem.Description);
        Assert.Empty(parent.Providers); Assert.Equal(new[] { "R" }, child.Providers);
        manager.Verify(m => m.GetAllAsync("U", "alice"), Times.Once);
        Assert.Equal(400, (int)(await Assert.ThrowsAsync<RamshaErrorException>(() => app.GetEditorAsync("unknown", "alice"))).Status);
    }

    [Fact]
    public async Task Every_application_entry_point_authorizes_before_any_catalog_or_assignment_access()
    {
        var definitions = new Mock<IPermissionDefinitionManager>(MockBehavior.Strict);
        var manager = new Mock<IPermissionManager>(MockBehavior.Strict);
        var denied = new Mock<IPermissionManagementAuthorizer>();
        denied.Setup(a => a.AuthorizeAsync(It.IsAny<PermissionManagementResource>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException((RamshaResultStatus)403, "Denied"));
        using var services = Services(manager.Object, definitions.Object, denied.Object);
        var app = services.GetRequiredService<PermissionsService>();
        Func<Task>[] calls = [() => app.GetDefinitionsAsync(), () => app.GetProvidersAsync(),
            () => app.GetEditorAsync("R", "role"), () => app.GetAllAsync("R", "role"),
            () => app.GetAsync("p", "R", "role"), () => app.AssignAsync("p", "R", "role"),
            () => app.RevokeAsync("p", "R", "role"),
            () => app.UpdateAsync(new("R", "role", [new("p", true)]))];
        foreach (var call in calls)
            Assert.Equal(403, (int)(await Assert.ThrowsAsync<RamshaErrorException>(call)).Status);
        definitions.VerifyNoOtherCalls(); manager.VerifyNoOtherCalls();
        denied.Verify(a => a.AuthorizeAsync(It.Is<PermissionManagementResource>(r => r.ProviderName == "R" &&
            r.ProviderKey == "role" && r.Changes != null && r.Changes[0].Name == "p" && r.Changes[0].IsEnabled),
            It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Theory]
    [InlineData(false, false, 401)]
    [InlineData(true, false, 403)]
    [InlineData(true, true, 200)]
    public async Task Default_authorizer_requires_authentication_and_the_management_claim(bool authenticated, bool admin, int status)
    {
        var identity = new ClaimsIdentity(admin ? [new Claim(PermissionManagementPolicies.ManagementClaim, "true")] : [],
            authenticated ? "test" : null);
        var principal = new Mock<IPrincipalAccessor>();
        principal.SetupGet(p => p.Principal).Returns(new ClaimsPrincipal(identity));
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(principal.Object);
        services.AddAuthorizationCore(PermissionManagementPolicies.Configure);
        services.AddTransient<PermissionManagementAuthorizer>();
        using var root = services.BuildServiceProvider();
        var authorizer = root.GetRequiredService<PermissionManagementAuthorizer>();
        var resource = new PermissionManagementResource(PermissionManagementOperation.ReadAssignments, "R", "cashier");
        if (status == 200) await authorizer.AuthorizeAsync(resource);
        else Assert.Equal(status, (int)(await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(resource))).Status);
    }

    [Fact]
    public async Task Resource_aware_policy_receives_target_and_changes_for_ERP_delegation_checks()
    {
        var principal = new Mock<IPrincipalAccessor>();
        principal.SetupGet(p => p.Principal).Returns(new ClaimsPrincipal(new ClaimsIdentity([], "test")));
        var authorization = new Mock<IAuthorizationService>();
        var resource = new PermissionManagementResource(PermissionManagementOperation.UpdateAssignments, "UC", "user-company-key", [new("p", true)]);
        authorization.Setup(a => a.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), resource, PermissionManagementPolicies.Manage))
            .ReturnsAsync(AuthorizationResult.Success());
        await new PermissionManagementAuthorizer(principal.Object, authorization.Object).AuthorizeAsync(resource);
        authorization.Verify(a => a.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), resource, PermissionManagementPolicies.Manage), Times.Once);
    }

    [Fact]
    public async Task Manual_construction_without_management_authorization_fails_closed()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var app = new PermissionsService(Mock.Of<IPermissionManager>(), Mock.Of<IPermissionDefinitionManager>(),
            new PermissionProviderResolversManager(services, Options.Create(new RamshaPermissionOptions())));
        Assert.Equal(403, (int)(await Assert.ThrowsAsync<RamshaErrorException>(() => app.GetDefinitionsAsync())).Status);
    }

    private static ServiceProvider Services(IPermissionManager manager, IPermissionDefinitionManager definitions,
        IPermissionManagementAuthorizer? authorizer = null)
    {
        var options = new RamshaPermissionOptions();
        options.ValueResolvers.Add<PermissionDefinitionTests.UserResolver>();
        options.ValueResolvers.Add<PermissionDefinitionTests.RoleResolver>();
        var services = new ServiceCollection().AllowPermissionManagementForTests();
        if (authorizer is not null) services.AddSingleton(authorizer);
        return services.AddSingleton(manager).AddSingleton(definitions)
            .AddSingleton<IOptions<RamshaPermissionOptions>>(Options.Create(options))
            .AddSingleton<PermissionDefinitionTests.UserResolver>().AddSingleton<PermissionDefinitionTests.RoleResolver>()
            .AddSingleton<PermissionProviderResolversManager>().AddTransient<PermissionsService>().BuildServiceProvider();
    }
}
