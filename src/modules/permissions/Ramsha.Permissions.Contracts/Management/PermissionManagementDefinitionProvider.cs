using Microsoft.Extensions.Options;
using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>
/// Declares the permission management capability hierarchy using configured root names.
/// </summary>
public sealed class PermissionManagementDefinitionProvider(IOptions<PermissionManagementOptions> options) : IPermissionDefinitionProvider
{
    /// <inheritdoc />
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaPermissionsUiResource>(key);
        context.Group(PermissionManagementPermissions.GroupName, group =>
        {
            group.DisplayName(L("Permissions"));
            group.Permission(options.Value.PermissionName).DisplayName(L("Permissions")).Children(children =>
            {
                children.Permission(options.Value.ManagePermissionName).DisplayName(L("ManagePermissions"));
                children.Permission(options.Value.ManageGlobalPermissionName).DisplayName(L("ManageGlobalPermissions")).WithProviders(["U"]);
                children.Permission(options.Value.ManageRoleAssignmentsPermissionName).DisplayName(L("ManageRoleAssignments"));
            });
        });
    }
}
