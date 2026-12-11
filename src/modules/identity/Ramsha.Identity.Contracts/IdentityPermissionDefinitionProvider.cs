using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Identity.Shared;

namespace Ramsha.Identity.Contracts;

public sealed class IdentityPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaIdentityUiResource>(key);
        context.Group(IdentityPermissions.GroupName, group =>
        {
            group.DisplayName(L("identity.permissions"));
            group.Permission(IdentityPermissions.Users.Default).DisplayName(L(IdentityPermissions.Users.Default)).Children(children =>
            {
                children.Permission(IdentityPermissions.Users.Create).DisplayName(L(IdentityPermissions.Users.Create));
                children.Permission(IdentityPermissions.Users.Update).DisplayName(L(IdentityPermissions.Users.Update));
                children.Permission(IdentityPermissions.Users.Delete).DisplayName(L(IdentityPermissions.Users.Delete));
                children.Permission(IdentityPermissions.Users.ManageRoles).DisplayName(L(IdentityPermissions.Users.ManageRoles));
                children.Permission(IdentityPermissions.Users.ChangePassword).DisplayName(L(IdentityPermissions.Users.ChangePassword));
                children.Permission(IdentityPermissions.Users.SetPassword).DisplayName(L(IdentityPermissions.Users.SetPassword));
                children.Permission(IdentityPermissions.Users.SetEmail).DisplayName(L(IdentityPermissions.Users.SetEmail));
                children.Permission(IdentityPermissions.Users.SetUserName).DisplayName(L(IdentityPermissions.Users.SetUserName));
                children.Permission(IdentityPermissions.Users.ManageLockout).DisplayName(L(IdentityPermissions.Users.ManageLockout));
            });
            group.Permission(IdentityPermissions.Roles.Default).DisplayName(L(IdentityPermissions.Roles.Default)).Children(children =>
            {
                children.Permission(IdentityPermissions.Roles.Create).DisplayName(L(IdentityPermissions.Roles.Create));
                children.Permission(IdentityPermissions.Roles.Update).DisplayName(L(IdentityPermissions.Roles.Update));
                children.Permission(IdentityPermissions.Roles.Delete).DisplayName(L(IdentityPermissions.Roles.Delete));
            });
        });
    }
}
