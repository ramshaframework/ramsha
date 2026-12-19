using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.Permissions;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;
using Ramsha.Security.Claims;
using Ramsha.Settings;

namespace Ramsha.Tests;

public class PermissionPolicyTests
{
    [Fact]
    public void Definitions_are_global_non_public_and_not_self_editable()
    {
        var context = new SettingDefinitionContext();
        new PermissionsSettingDefinitionProvider(Options.Create(new PermissionPolicyOptions())).Define(context);
        var definitions = context.GetGroup(PermissionSettingNames.Group)!.SettingDefinitions;
        Assert.Equal(10, definitions.Count);
        Assert.All(definitions, d =>
        {
            Assert.Equal(typeof(bool), d.ValueType);
            Assert.Equal(new[] { "G", "M" }, d.Providers);
            Assert.False(d.IsUserEditable); Assert.False(d.IsVisibleToClients);
            Assert.NotNull(d.LocalizableDisplayName); Assert.NotNull(d.LocalizableDescription);
        });
    }

    [Fact]
    public async Task Snapshot_is_pinned_per_scope_fresh_next_scope_and_revision_tracks_effective_policy()
    {
        var limits = new PermissionPolicyOptions();
        var values = PermissionSettingNames.Defaults(limits).ToDictionary(x => x.Key, x => (object?)x.Value);
        var resolver = new Mock<ISettingResolver>();
        resolver.Setup(x => x.ResolveManyAsync(It.IsAny<IEnumerable<string>>())).ReturnsAsync(() => values);
        var first = new PermissionPolicyAccessor(resolver.Object, Options.Create(limits));
        var before = await first.GetAsync();
        values[PermissionSettingNames.RoleCompanyInheritance] = false;
        Assert.Same(before, await first.GetAsync());
        Assert.True((await first.GetAsync()).RoleCompanyInheritance);
        resolver.Verify(x => x.ResolveManyAsync(It.IsAny<IEnumerable<string>>()), Times.Once);
        var after = await new PermissionPolicyAccessor(resolver.Object, Options.Create(limits)).GetAsync();
        Assert.False(after.RoleCompanyInheritance); Assert.NotEqual(before.Revision, after.Revision);
    }

    [Fact]
    public async Task Persisted_values_cannot_expand_host_limits_and_invalid_reads_fail_closed()
    {
        var limits = new PermissionPolicyOptions { RoleCompanyInheritance = false };
        limits.EditableProviders.Remove("RCB");
        var values = PermissionSettingNames.Defaults(limits).ToDictionary(x => x.Key, _ => (object?)true);
        var resolver = new Mock<ISettingResolver>();
        resolver.Setup(x => x.ResolveManyAsync(It.IsAny<IEnumerable<string>>())).ReturnsAsync(() => values);
        var policy = await new PermissionPolicyAccessor(resolver.Object, Options.Create(limits)).GetAsync();
        Assert.False(policy.RoleCompanyInheritance); Assert.False(policy.CanManage("RCB"));
        values[PermissionSettingNames.UserCompanyInheritance] = "invalid";
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PermissionPolicyAccessor(resolver.Object, Options.Create(limits)).GetAsync());
        values.Remove(PermissionSettingNames.UserCompanyInheritance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PermissionPolicyAccessor(resolver.Object, Options.Create(limits)).GetAsync());
    }

    [Fact]
    public async Task Policy_validator_rejects_non_global_values_and_expansion_of_host_limits()
    {
        var limits = new PermissionPolicyOptions { RoleCompanyInheritance = false };
        var validator = new PermissionPolicySettingValidator(Options.Create(limits));
        var definition = SettingDefinition.Create(PermissionSettingNames.RoleCompanyInheritance, false);
        await validator.ValidateAsync(definition, false, "G", "");
        await Assert.ThrowsAsync<RamshaErrorException>(() => validator.ValidateAsync(definition, true, "G", ""));
        await Assert.ThrowsAsync<RamshaErrorException>(() => validator.ValidateAsync(definition, false, "U", "actor"));
        await Assert.ThrowsAsync<RamshaErrorException>(() => validator.ValidateAsync(definition, "false", "G", ""));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Policy_writes_and_resets_require_direct_global_management(bool reset)
    {
        var actor = Guid.NewGuid(); var management = new PermissionManagementOptions { PermissionName = "security" };
        var principal = new Mock<IPrincipalAccessor>();
        principal.SetupGet(x => x.Principal).Returns(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, actor.ToString("D"))], "test")));
        var users = new Mock<IUserFinder<Guid>>();
        users.Setup(x => x.FindAsync(actor, default)).ReturnsAsync(new UserInfo<Guid>(actor, "actor"));
        var rows = new List<Permission>();
        var repository = new Mock<IPermissionRepository>();
        repository.Setup(x => x.AnyAsync(It.IsAny<Expression<Func<Permission, bool>>>(), default))
            .ReturnsAsync((Expression<Func<Permission, bool>> predicate, CancellationToken _) => rows.Any(predicate.Compile()));
        var guard = new PermissionPolicyMutationGuard(principal.Object, users.Object, repository.Object,
            Options.Create(management), Options.Create(new PermissionPolicyOptions()));
        var definition = SettingDefinition.Create(PermissionSettingNames.RoleCompanyInheritance, true);
        await Assert.ThrowsAsync<RamshaErrorException>(() => guard.AuthorizeAsync(definition, "G", "", reset));
        rows.Add(new() { Name = management.ManageGlobalPermissionName, ProviderName = "R", ProviderKey = "Admin" });
        await Assert.ThrowsAsync<RamshaErrorException>(() => guard.AuthorizeAsync(definition, "G", "", reset));
        rows.Add(new() { Name = management.ManageGlobalPermissionName, ProviderName = "U", ProviderKey = actor.ToString("D") });
        await guard.AuthorizeAsync(definition, "G", "", reset);
        await Assert.ThrowsAsync<RamshaErrorException>(() => guard.AuthorizeAsync(definition, "U", actor.ToString(), reset));
    }

    [Fact]
    public void Management_controls_are_separate_from_the_snapshot_inheritance_flags()
    {
        var policy = PermissionPolicySnapshot.Default with { BranchOverrideManagement = false, DirectUserGrantManagement = false };
        Assert.False(policy.CanManage("U")); Assert.False(policy.CanManage("UC")); Assert.False(policy.CanManage("UCB"));
        Assert.False(policy.CanManage("RCB")); Assert.True(policy.CanManage("RC")); Assert.True(policy.CanManage("R"));
        Assert.True(policy.RoleCompanyInheritance); Assert.True(policy.UserCompanyInheritance);
    }

    [Fact]
    public async Task Permissions_module_reads_defaults_without_settings_management_or_organization()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddPermissions());
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var policy = await scope.ServiceProvider.GetRequiredService<IPermissionPolicyAccessor>().GetAsync();
        Assert.True(policy.RoleCompanyInheritance); Assert.True(policy.UserCompanyInheritance);
        Assert.True(policy.CanManage("RCB"));
        Assert.Contains(scope.ServiceProvider.GetServices<ISettingMutationGuard>(), x => x is PermissionPolicyMutationGuard);
    }
}
