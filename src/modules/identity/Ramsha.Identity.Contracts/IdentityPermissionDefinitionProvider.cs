using Ramsha.Authorization;
using Ramsha.Identity.Shared;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Identity.Contracts;

/// <summary>
/// Declares global identity management permissions for users and roles.
/// </summary>
public sealed class IdentityPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    /// <inheritdoc />
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaIdentityUiResource>(key);
        context.Group(IdentityPermissions.GroupName, group =>
        {
            group.DisplayName(L("identity.permissions"));
            group.Permission(IdentityPermissions.Users.Default).DisplayName(L(IdentityPermissions.Users.Default)).WithProviders(["U", "R"]).Children(children =>
            {
                children.Permission(IdentityPermissions.Users.Create).DisplayName(L(IdentityPermissions.Users.Create)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Users.Update).DisplayName(L(IdentityPermissions.Users.Update)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Users.Delete).DisplayName(L(IdentityPermissions.Users.Delete)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Users.ManageRoles).DisplayName(L(IdentityPermissions.Users.ManageRoles)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Users.ChangePassword).DisplayName(L(IdentityPermissions.Users.ChangePassword)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Users.SetPassword).DisplayName(L(IdentityPermissions.Users.SetPassword)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Users.SetEmail).DisplayName(L(IdentityPermissions.Users.SetEmail)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Users.SetUserName).DisplayName(L(IdentityPermissions.Users.SetUserName)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Users.ManageLockout).DisplayName(L(IdentityPermissions.Users.ManageLockout)).WithProviders(["U", "R"]);
            });
            group.Permission(IdentityPermissions.Roles.Default).DisplayName(L(IdentityPermissions.Roles.Default)).WithProviders(["U", "R"]).Children(children =>
            {
                children.Permission(IdentityPermissions.Roles.Create).DisplayName(L(IdentityPermissions.Roles.Create)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Roles.Update).DisplayName(L(IdentityPermissions.Roles.Update)).WithProviders(["U", "R"]);
                children.Permission(IdentityPermissions.Roles.Delete).DisplayName(L(IdentityPermissions.Roles.Delete)).WithProviders(["U", "R"]);
            });
        });
    }
}
