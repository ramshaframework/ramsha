using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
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

    private static PermissionResolveContext Context() => new(new PermissionDefinition { Name = "Orders" },
        new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, "alice"), new Claim(ClaimTypes.Role, "GlobalAdmin")], "test")));
}
