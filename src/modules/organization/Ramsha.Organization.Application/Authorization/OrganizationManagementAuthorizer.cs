using Ramsha.Authorization;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;
using Ramsha.Security.Claims;

namespace Ramsha.Organization.Application;

/// <summary>
/// Default application authorizer delegating to <see cref="OrganizationScopeManagementAuthorizer"/> when available.
/// </summary>
public class OrganizationManagementAuthorizer(
    IPrincipalAccessor principal,
    IPermissionChecker checker,
    OrganizationScopeManagementAuthorizer? scoped = null) : IOrganizationManagementAuthorizer
{
    /// <inheritdoc />
    public async Task AuthorizeAsync(string permissionName, Guid? companyId = null, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        if (scoped is not null)
        {
            await scoped.AuthorizeAsync(permissionName, companyId, branchId, cancellationToken);
            return;
        }

        // Retain the old two-argument constructor for direct callers of global-only
        // operations. Delegation requires the full registered authorizer; never guess U.
        cancellationToken.ThrowIfCancellationRequested();
        if (principal.Principal?.Identities.Any(i => i.IsAuthenticated) != true)
        {
            throw new RamshaErrorException(RamshaResultStatus.Unauthenticated).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.AuthenticationIsRequired);
        }

        if (!OrganizationPermissions.IsGlobalOnly(permissionName) || companyId.HasValue || branchId.HasValue ||
            !await checker.IsAssignedAsync(principal.Principal, permissionName))
        {
            throw new RamshaErrorException(RamshaResultStatus.Forbidden).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.OrganizationManagementIsNotAllowed);
        }
    }
}
