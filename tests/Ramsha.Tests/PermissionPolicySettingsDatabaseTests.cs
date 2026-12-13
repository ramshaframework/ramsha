using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;
using Ramsha.Settings;

namespace Ramsha.Tests;

public sealed partial class SettingsTests
{
    [Fact]
    public async Task Persisted_permission_policy_updates_next_scope_revision_audit_and_reset_without_mutating_current_snapshot()
    {
        var audit = new Mock<IPermissionAuditWriter>();
        var entries = new List<PermissionAuditEntry>();
        audit.Setup(x => x.RecordAsync(It.IsAny<PermissionAuditEntry>(), It.IsAny<CancellationToken>()))
            .Callback((PermissionAuditEntry e, CancellationToken _) => entries.Add(e)).Returns(Task.CompletedTask);
        var revisions = new Mock<IPermissionRevisionInvalidator>();
        using var database = new Database(configure: services =>
        {
            services.AddOptions<PermissionPolicyOptions>();
            services.AddScoped<IPermissionPolicyAccessor, PermissionPolicyAccessor>();
            services.AddScoped<ISettingValueValidator, PermissionPolicySettingValidator>();
            services.AddScoped<ISettingChangeObserver, PermissionPolicyChangeObserver>();
            services.AddSingleton(audit.Object); services.AddSingleton(revisions.Object);
        });
        var context = new SettingDefinitionContext();
        new PermissionsSettingDefinitionProvider(Options.Create(new PermissionPolicyOptions())).Define(context);
        database.Definitions.AddRange(context.GetGroup(PermissionSettingNames.Group)!.SettingDefinitions);
        using var currentScope = database.Services.CreateScope();
        var accessor = currentScope.ServiceProvider.GetRequiredService<IPermissionPolicyAccessor>();
        var before = await accessor.GetAsync();
        Assert.True(before.RoleCompanyInheritance);
        await database.Manager.SetAsync(PermissionSettingNames.RoleCompanyInheritance, false, "G", null);
        Assert.Same(before, await accessor.GetAsync());
        using (var nextScope = database.Services.CreateScope())
        {
            var after = await nextScope.ServiceProvider.GetRequiredService<IPermissionPolicyAccessor>().GetAsync();
            Assert.False(after.RoleCompanyInheritance); Assert.NotEqual(before.Revision, after.Revision);
        }
        Assert.Equal("Permission.Policy.Set", Assert.Single(entries).Operation);
        await database.Manager.DeleteAsync(PermissionSettingNames.RoleCompanyInheritance, "G", null);
        using (var resetScope = database.Services.CreateScope())
            Assert.True((await resetScope.ServiceProvider.GetRequiredService<IPermissionPolicyAccessor>().GetAsync()).RoleCompanyInheritance);
        Assert.Equal("Permission.Policy.Reset", entries.Last().Operation);
        revisions.Verify(x => x.BumpGlobalAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}
