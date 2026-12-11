using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Organization.Identity;
using Moq;
using Ramsha.Authorization;

namespace Ramsha.Tests;

public class RolePermissionResolverTests
{
    [Fact]
    public async Task Default_role_keys_are_authenticated_claim_values_with_deduplication_and_custom_role_types()
    {
        var identity = new ClaimsIdentity([
            new Claim("custom-role", "Cashier"), new Claim("custom-role", "Cashier"),
            new Claim(ClaimTypes.Role, "Manager"), new Claim("custom-role", " ")], "test", "name", "custom-role");
        var principal = new ClaimsPrincipal([identity, new ClaimsIdentity([new Claim(ClaimTypes.Role, "Forged")])]);
        Assert.Equal(new[] { "Cashier", "Manager" }, await new ClaimsRolePermissionKeyProvider().GetRoleKeysAsync(principal));
    }

    [Fact]
    public async Task R_unions_role_grants_and_ignores_blank_duplicate_and_missing_keys()
    {
        var store = new Mock<IPermissionStore>();
        store.Setup(s => s.IsAssignedAsync("Orders", "R", "manager-id")).ReturnsAsync(true);
        var keys = new Mock<IRolePermissionKeyProvider>();
        keys.Setup(s => s.GetRoleKeysAsync(It.IsAny<ClaimsPrincipal>()))
            .ReturnsAsync(["", "cashier-id", "cashier-id", "manager-id"]);
        var resolver = new RolePermissionValueResolver(store.Object, keys.Object);
        Assert.Equal(PermissionStatus.Allow, await resolver.ResolveAsync(Context()));
        store.Verify(s => s.IsAssignedAsync("Orders", "R", "cashier-id"), Times.Once);
        store.Verify(s => s.IsAssignedAsync("Orders", "R", "manager-id"), Times.Once);
        store.Verify(s => s.IsAssignedAsync(It.IsAny<string>(), "U", It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Custom_global_role_source_does_not_implicitly_fall_back_to_claims()
    {
        var store = new Mock<IPermissionStore>();
        store.Setup(s => s.IsAssignedAsync("Orders", "R", "GlobalAdmin")).ReturnsAsync(true);
        var keys = new Mock<IRolePermissionKeyProvider>();
        keys.Setup(s => s.GetRoleKeysAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(Array.Empty<string>());
        var resolver = new RolePermissionValueResolver(store.Object, keys.Object);
        Assert.Equal(PermissionStatus.None, await resolver.ResolveAsync(Context()));
        store.VerifyNoOtherCalls();
        Assert.Equal(PermissionStatus.None, await resolver.ResolveAsync(new(new PermissionDefinition { Name = "Orders" }, null)));
    }

    [Fact]
    public void Authorization_services_keep_host_role_key_source_and_register_builtin_R()
    {
        var keys = Mock.Of<IRolePermissionKeyProvider>();
        var services = new ServiceCollection();
        services.AddSingleton(keys);
        services.AddLogging();
        services.AddAuthorizationServices();
        using var root = services.BuildServiceProvider();
        using var scope = root.CreateScope();
        Assert.Same(keys, scope.ServiceProvider.GetRequiredService<IRolePermissionKeyProvider>());
        Assert.Equal("R", scope.ServiceProvider.GetRequiredService<RolePermissionValueResolver>().GetProviderName());
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public async Task Independent_global_and_scoped_R_sources_union_under_one_logical_provider(bool global, bool scoped, bool expected)
    {
        var store = new Mock<IPermissionStore>();
        store.Setup(x => x.IsAssignedAsync("Orders", "R", "GlobalAdmin")).ReturnsAsync(global);
        store.Setup(x => x.IsAssignedAsync("Orders", "R", "BranchManager")).ReturnsAsync(scoped);
        var globalKeys = new Mock<IRolePermissionKeyProvider>();
        globalKeys.Setup(x => x.GetRoleKeysAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(["GlobalAdmin"]);
        var scopedKeys = new Mock<IScopedRolePermissionKeyProvider>();
        scopedKeys.Setup(x => x.GetRoleKeysAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(["BranchManager", "BranchManager", ""]);
        var services = new ServiceCollection();
        services.AddSingleton(store.Object); services.AddSingleton(globalKeys.Object); services.AddSingleton(scopedKeys.Object);
        services.AddTransient<RolePermissionValueResolver>(); services.AddTransient<ScopedRolePermissionValueResolver>();
        var options = new RamshaPermissionOptions();
        options.ValueResolvers.TryAdd<RolePermissionValueResolver>(); options.ValueResolvers.TryAdd<ScopedRolePermissionValueResolver>();
        using var root = services.BuildServiceProvider();
        var manager = new PermissionProviderResolversManager(root, Options.Create(options));
        Assert.Equal(2, manager.PermissionResolvers.Count);
        Assert.All(manager.PermissionResolvers, resolver => Assert.Equal("R", resolver.GetProviderName()));
        var definitions = new Mock<IPermissionDefinitionStore>();
        definitions.Setup(x => x.GetPermissionAsync("Orders")).ReturnsAsync(new PermissionDefinition { Name = "Orders", Providers = ["R"] });
        var checker = new PermissionChecker(manager, definitions.Object);
        Assert.Equal(expected, await checker.IsAssignedAsync(Context().Principal, "Orders"));
        store.Verify(x => x.IsAssignedAsync("Orders", "R", "GlobalAdmin"), Times.Once);
        store.Verify(x => x.IsAssignedAsync("Orders", "R", "BranchManager"), Times.Once);
        foreach (var resolver in manager.PermissionResolvers)
            Assert.Equal(PermissionStatus.None, await resolver.ResolveAsync(new(new PermissionDefinition { Name = "Orders" }, null)));
    }

    [Fact]
    public async Task Multiple_sources_preserve_Deny_precedence_and_permission_provider_allowlists()
    {
        var services = new ServiceCollection();
        services.AddSingleton<AllowRoleSource>(); services.AddSingleton<DenyRoleSource>();
        var options = new RamshaPermissionOptions();
        options.ValueResolvers.TryAdd<AllowRoleSource>(); options.ValueResolvers.TryAdd<DenyRoleSource>();
        using var root = services.BuildServiceProvider();
        var manager = new PermissionProviderResolversManager(root, Options.Create(options));
        Assert.Equal(2, manager.PermissionResolvers.Count);
        var definition = new PermissionDefinition { Name = "Orders", Providers = ["R"] };
        var definitions = new Mock<IPermissionDefinitionStore>();
        definitions.Setup(x => x.GetPermissionAsync("Orders")).ReturnsAsync(definition);
        var checker = new PermissionChecker(manager, definitions.Object);
        Assert.False(await checker.IsAssignedAsync(Context().Principal, "Orders"));
        definition.Providers = ["U"];
        Assert.False(await checker.IsAssignedAsync(Context().Principal, "Orders"));
    }

    public sealed class AllowRoleSource() : PermissionValueResolver("R")
    {
        public override Task<PermissionStatus> ResolveAsync(PermissionResolveContext context) => Task.FromResult(PermissionStatus.Allow);
    }
    public sealed class DenyRoleSource() : PermissionValueResolver("R")
    {
        public override Task<PermissionStatus> ResolveAsync(PermissionResolveContext context) => Task.FromResult(PermissionStatus.Deny);
    }

    private static PermissionResolveContext Context() => new(new PermissionDefinition { Name = "Orders" },
        new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, "alice"), new Claim(ClaimTypes.Role, "GlobalAdmin")], "test")));
}
