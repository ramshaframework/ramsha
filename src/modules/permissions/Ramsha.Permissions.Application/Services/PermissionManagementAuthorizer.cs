using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Ramsha.Permissions.Contracts;
using Ramsha.Security.Claims;

namespace Ramsha.Permissions.Application;

public sealed class PermissionManagementAuthorizer(IPrincipalAccessor principal, IAuthorizationService authorization)
    : IPermissionManagementAuthorizer
{
    public async Task AuthorizeAsync(PermissionManagementResource resource, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = principal.Principal ?? new ClaimsPrincipal();
        if (!user.Identities.Any(i => i.IsAuthenticated))
            throw new RamshaErrorException((RamshaResultStatus)401, "Authentication is required.");
        if (!(await authorization.AuthorizeAsync(user, resource, PermissionManagementPolicies.Manage)).Succeeded)
            throw new RamshaErrorException((RamshaResultStatus)403, "Permission management is not allowed for this target.");
    }
}
