using System.Security.Claims;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.Security.Claims;
using Ramsha.Settings;

namespace Ramsha.Permissions.Domain;

/// <summary>Settings.Update alone must never let a delegate change the security engine's policy.</summary>
public sealed class PermissionPolicyMutationGuard(
    IPrincipalAccessor principals,
    IUserFinder<Guid> users,
    IPermissionRepository grants,
    IOptions<PermissionManagementOptions> management,
    IOptions<PermissionPolicyOptions> limits)
    : ISettingMutationGuard
{
    /// <inheritdoc />
    public async Task AuthorizeAsync(SettingDefinition definition, string providerName, string? providerKey, bool resetting)
    {
        if (!PermissionSettingNames.Defaults(limits.Value).ContainsKey(definition.Name))
        {
            return;
        }

        var actor = principals.Principal;
        if (actor?.Identities.Any(x => x.IsAuthenticated) != true ||
            !Guid.TryParse(actor.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? actor.FindFirst("sub")?.Value, out var user) || user == Guid.Empty ||
            providerName != "G" || !string.IsNullOrEmpty(providerKey) ||
            await users.FindAsync(user) is not { IsLockedOut: false } ||
            !await grants.AnyAsync(p => p.ProviderName == PermissionProviderNames.User &&
                p.ProviderKey == ScopedPermissionKey.BuildUser(user) && !p.IsDenied && p.Name == management.Value.ManageGlobalPermissionName))
        {
            throw new RamshaErrorException((RamshaResultStatus)403)
                .WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.PolicyRequiresGlobalManagement);
        }
    }
}
