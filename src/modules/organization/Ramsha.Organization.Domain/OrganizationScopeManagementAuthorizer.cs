using System.Security.Claims;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;
using Ramsha.Security.Claims;

namespace Ramsha.Organization.Domain;

/// <summary>
/// Authorizes the actual resource, never the caller's ambient HTTP selection.
/// A direct U grant of the exact capability preserves system-administrator behavior.
/// </summary>
public sealed class OrganizationScopeManagementAuthorizer(
    IPrincipalAccessor principals,
    IPermissionChecker checker,
    IPermissionStore grants,
    IUserFinder<Guid> users,
    ICurrentOrganization current,
    IOrganizationScopeAccessValidator access)
    : IOrganizationScopeManagementAuthorizer
{
    /// <inheritdoc />
    public async Task AuthorizeAsync(
        string permissionName,
        Guid? companyId = null,
        Guid? branchId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var principal = principals.Principal;
        if (principal?.Identities.Any(x => x.IsAuthenticated) != true ||
            !Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value, out var actor) || actor == Guid.Empty)
        {
            throw new RamshaErrorException(RamshaResultStatus.Unauthenticated)
                .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.AuthenticationIsRequired);
        }

        if (await users.FindAsync(actor, cancellationToken) is not { IsLockedOut: false })
        {
            throw Denied();
        }

        if (companyId == Guid.Empty || branchId == Guid.Empty)
        {
            throw Denied();
        }

        // Membership is not a prerequisite for globally granted administration, including
        // reactivation/cleanup of inactive scopes. GlobalOrganizationAccess alone never grants authority.
        if (await grants.IsAssignedAsync(permissionName, "U", actor.ToString()))
        {
            return;
        }

        if (OrganizationPermissions.IsGlobalOnly(permissionName) || companyId is null)
        {
            throw Denied();
        }

        if (branchId.HasValue && !OrganizationPermissions.ProvidersFor(permissionName).Contains("UCB"))
        {
            throw Denied();
        }

        var allowed = branchId.HasValue
            ? await access.HasScopeAccessAsync(actor, companyId.Value, branchId, cancellationToken)
            : await access.HasAllBranchesAccessAsync(actor, companyId.Value, cancellationToken);
        if (!allowed)
        {
            throw Denied();
        }

        using var scope = current.Change(companyId, branchId);
        if (!await checker.IsAssignedAsync(principal, permissionName))
        {
            throw Denied();
        }
    }

    private static RamshaErrorException Denied() => new RamshaErrorException(RamshaResultStatus.Forbidden)
        .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.OrganizationManagementIsNotAllowed);
}
