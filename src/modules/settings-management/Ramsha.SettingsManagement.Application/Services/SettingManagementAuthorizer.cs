using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Ramsha.Security.Claims;
using Ramsha.Security.Users;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Application;

/// <summary>
/// Default authorizer granting privileged access via permissions or self-service access for user-editable own settings.
/// </summary>
public sealed class SettingManagementAuthorizer(
    IPrincipalAccessor principal,
    ICurrentUser currentUser,
    IAuthorizationService authorization) : ISettingManagementAuthorizer
{
    /// <inheritdoc />
    public async Task<SettingManagementAccess> AuthorizeAsync(SettingManagementResource resource)
    {
        var user = principal.Principal ?? new ClaimsPrincipal();
        if (user.Identity?.IsAuthenticated != true)
        {
            throw new RamshaErrorException((RamshaResultStatus)401).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.AuthenticationIsRequired);
        }

        if ((await authorization.AuthorizeAsync(user, resource, resource.Operation switch
        {
            SettingManagementOperation.Write => SettingsManagementPermissions.Update,
            SettingManagementOperation.Reset => SettingsManagementPermissions.Reset,
            _ => SettingsManagementPermissions.Default
        })).Succeeded)
        {
            return new(true);
        }

        var ownUser = resource.ProviderName == "U" && !string.IsNullOrWhiteSpace(currentUser.Id) &&
            (resource.Operation == SettingManagementOperation.DiscoverProvider || resource.ProviderKey == currentUser.Id);
        if (!ownUser || (resource.SettingName is not null && (!resource.IsUserEditable || resource.IsSecret)))
        {
            throw new RamshaErrorException((RamshaResultStatus)403).WithLocalizedMessage<RamshaSettingsManagementResource>(SettingsManagementMessageKeys.YouCannotManageThisSettingsTarget);
        }

        return new(false);
    }
}
