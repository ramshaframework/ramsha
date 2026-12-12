using Ramsha.Authorization;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;
using Ramsha.Security.Claims;

namespace Ramsha.Organization.Application;

public class OrganizationManagementAuthorizer(IPrincipalAccessor principal, IPermissionChecker checker) : IOrganizationManagementAuthorizer
{
    public async Task AuthorizeAsync(string permissionName, Guid? companyId = null, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (principal.Principal?.Identities.Any(i => i.IsAuthenticated) != true)
            throw new RamshaErrorException((RamshaResultStatus)401).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.AuthenticationIsRequired);
        if (!await checker.IsAssignedAsync(principal.Principal, permissionName))
            throw new RamshaErrorException((RamshaResultStatus)403).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.OrganizationManagementIsNotAllowed);
    }
}
