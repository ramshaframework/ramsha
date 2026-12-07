using System.Security.Claims;
using Erp.Examples.Permissions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;

namespace Ramsha.Tests;

public class ErpPermissionResolverExampleTests
{
    private static readonly Guid CompanyA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CompanyB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Branch1 = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Branch2 = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly ClaimsPrincipal Principal = new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, "alice")], "test"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Registration_replaces_defaults_and_resolves_exactly_the_selected_providers(bool global)
    {
        using var root = Services(global);
        using var scope = root.CreateScope();
        var providers = scope.ServiceProvider.GetRequiredService<PermissionProviderResolversManager>()
            .PermissionResolvers.Select(p => p.GetProviderName()).ToArray();
        Assert.Equal(global ? new[] { "U", "R", "UC", "UCB" } : new[] { "R", "UC", "UCB" }, providers);
    }

    [Fact]
    public async Task Scoped_role_grants_do_not_escape_the_company_or_branch()
    {
        using var root = Services();
        using var request = root.CreateScope();
        var services = request.ServiceProvider;
        var current = services.GetRequiredService<TestScope>();
        var checker = services.GetRequiredService<IPermissionChecker>();
        current.Value = new(CompanyA, Branch1);
        Assert.True(await checker.IsAssignedAsync(Principal, "RolePermission"));
        current.Value = new(CompanyA, Branch2);
        Assert.False(await checker.IsAssignedAsync(Principal, "RolePermission"));
        current.Value = new(CompanyA, null);
        Assert.False(await checker.IsAssignedAsync(Principal, "RolePermission"));
        current.Value = new(CompanyB, Branch2);
        Assert.True(await checker.IsAssignedAsync(Principal, "RolePermission"));
        current.Value = new(CompanyB, null);
        Assert.True(await checker.IsAssignedAsync(Principal, "RolePermission"));
        // Never grant another user the same role because their current company happens to match.
        var bob = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "bob")], "test"));
        Assert.False(await checker.IsAssignedAsync(bob, "RolePermission"));
    }

    [Fact]
    public async Task Direct_grants_use_exact_scopes_and_never_expand_a_branch_to_all_branches()
    {
        using var root = Services();
        using var request = root.CreateScope();
        var services = request.ServiceProvider;
        var current = services.GetRequiredService<TestScope>();
        var checker = services.GetRequiredService<IPermissionChecker>();
        current.Value = new(CompanyA, Branch1);
        Assert.True(await checker.IsAssignedAsync(Principal, "CompanyPermission"));
        Assert.True(await checker.IsAssignedAsync(Principal, "BranchPermission"));
        current.Value = new(CompanyA, Branch2);
        Assert.True(await checker.IsAssignedAsync(Principal, "CompanyPermission"));
        Assert.False(await checker.IsAssignedAsync(Principal, "BranchPermission"));
        current.Value = new(CompanyA, null);
        Assert.True(await checker.IsAssignedAsync(Principal, "CompanyPermission"));
        Assert.False(await checker.IsAssignedAsync(Principal, "BranchPermission"));
        current.Value = new(CompanyB, Branch1);
        Assert.False(await checker.IsAssignedAsync(Principal, "CompanyPermission"));
        Assert.False(await checker.IsAssignedAsync(Principal, "BranchPermission"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Global_U_is_explicit_opt_in_and_scoped_denial_is_not_overridden_by_U(bool global)
    {
        using var root = Services(global);
        using var request = root.CreateScope();
        var services = request.ServiceProvider;
        var current = services.GetRequiredService<TestScope>();
        var checker = services.GetRequiredService<IPermissionChecker>();
        current.Value = new(CompanyA, Branch2);
        Assert.Equal(global, await checker.IsAssignedAsync(Principal, "GlobalPermission"));
        current.Value = null;
        Assert.False(await checker.IsAssignedAsync(Principal, "GlobalPermission"));
        current.Value = new(Guid.Empty, null);
        Assert.False(await checker.IsAssignedAsync(Principal, "GlobalPermission"));
        current.Value = new(CompanyA, Guid.Empty);
        Assert.False(await checker.IsAssignedAsync(Principal, "GlobalPermission"));
        Assert.False(await checker.IsAssignedAsync(new ClaimsPrincipal(), "GlobalPermission"));
        // Host scope/authentication checks are still required when allowlists skip scoped resolvers.
    }

    [Fact]
    public async Task Separate_request_scopes_do_not_share_current_scope_or_cached_resolvers()
    {
        using var root = Services();
        using var first = root.CreateScope();
        using var second = root.CreateScope();
        first.ServiceProvider.GetRequiredService<TestScope>().Value = new(CompanyA, Branch1);
        second.ServiceProvider.GetRequiredService<TestScope>().Value = new(CompanyA, Branch2);
        Assert.True(await first.ServiceProvider.GetRequiredService<IPermissionChecker>().IsAssignedAsync(Principal, "BranchPermission"));
        Assert.False(await second.ServiceProvider.GetRequiredService<IPermissionChecker>().IsAssignedAsync(Principal, "BranchPermission"));
    }

    [Fact]
    public void Composite_keys_are_stable_and_escape_user_controlled_separators()
    {
        var key = ErpPermissionKeys.UserCompany("alice;c=other", CompanyA);
        Assert.Equal($"v1:u=alice%3Bc%3Dother;c={CompanyA:N}", key);
        Assert.Equal(key + $";b={Branch1:N}", ErpPermissionKeys.UserBranch("alice;c=other", CompanyA, Branch1));
        Assert.NotEqual(key, ErpPermissionKeys.UserCompany("alice", CompanyA));
    }

    private static ServiceProvider Services(bool global = false)
    {
        var store = new Mock<IPermissionStore>();
        store.Setup(s => s.IsAssignedAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((string name, string provider, string key) => (name, provider, key) switch
            {
                ("RolePermission", "R", "cashier" or "manager") => true,
                ("CompanyPermission", "UC", _) => key == ErpPermissionKeys.UserCompany("alice", CompanyA),
                ("BranchPermission", "UCB", _) => key == ErpPermissionKeys.UserBranch("alice", CompanyA, Branch1),
                ("GlobalPermission", "U", "alice") => true,
                _ => false
            });
        var definitions = new Mock<IPermissionDefinitionStore>();
        definitions.Setup(d => d.GetPermissionAsync(It.IsAny<string>()))
            .ReturnsAsync((string name) => new PermissionDefinition { Name = name, GroupName = "ERP" });
        var services = new ServiceCollection();
        services.AddSingleton(store.Object);
        services.AddSingleton(definitions.Object);
        services.AddScoped<IPermissionChecker, PermissionChecker>();
        services.AddScoped<PermissionProviderResolversManager>();
        // Simulate the framework default; PostConfigure must replace it even when configured later.
        services.AddErpPermissionResolvers<TestScope, TestRoles>(global);
        services.Configure<RamshaPermissionOptions>(o => o.ValueResolvers.Add<UserPermissionValueResolver>());
        services.AddScoped(s => (TestScope)s.GetRequiredService<IErpPermissionScopeReader>());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public sealed class TestScope : IErpPermissionScopeReader
    {
        public ErpPermissionScope? Value { get; set; }
        public Task<ErpPermissionScope?> GetValidatedAsync(string userId) => Task.FromResult(Value);
    }

    public sealed class TestRoles : IErpScopedRoleReader
    {
        public Task<IReadOnlyList<string>> GetRoleIdsAsync(string userId, ErpPermissionScope scope)
        {
            IReadOnlyList<string> roles = userId != "alice" ? []
                : scope.CompanyId == CompanyA && scope.BranchId == Branch1 ? ["cashier"]
                : scope.CompanyId == CompanyB ? ["manager"] : [];
            return Task.FromResult(roles);
        }
    }
}
