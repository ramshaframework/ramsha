using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Organization.Permissions;

/// <summary>
/// A coarse endpoint gate across accessible scopes. The Organization application
/// authorizer and assignment policies still authorize the exact target and mutation.
/// Never evaluate a target editor against the caller's active session headers.
/// </summary>
public sealed class RoleAssignmentPermissionRequirement : IAuthorizationRequirement;

/// <summary>
/// Authorization handler satisfying <see cref="RoleAssignmentPermissionRequirement"/> for actors who can read the permission catalog or manage globally.
/// </summary>
public sealed class RoleAssignmentPermissionHandler(IServiceProvider services)
    : AuthorizationHandler<RoleAssignmentPermissionRequirement>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, RoleAssignmentPermissionRequirement requirement)
    {
        if (!context.User.Identities.Any(i => i.IsAuthenticated))
        {
            return;
        }

        var access = services.GetService<IPermissionManagementAccess>();
        if (access is null)
        {
            return;
        }

        try
        {
            var (actor, actorId) = await access.RequireAuthenticatedActiveActorAsync();
            var capabilities = await access.EvaluateActorCapabilitiesAsync(actor, actorId);
            if (capabilities.CanReadCatalog || capabilities.HasManageGlobal)
            {
                context.Succeed(requirement);
            }
        }
        catch (RamshaErrorException error) when ((int)error.Status is 401 or 403)
        {
        }
    }
}
