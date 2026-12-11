using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Organization;

/// <summary>
/// A coarse endpoint gate across accessible scopes. The Organization application
/// authorizer and assignment policies still authorize the exact target and mutation.
/// Never evaluate a target editor against the caller's active session headers.
/// </summary>
public sealed class RoleAssignmentPermissionRequirement : IAuthorizationRequirement;

public sealed class RoleAssignmentPermissionHandler(IServiceProvider services)
    : AuthorizationHandler<RoleAssignmentPermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, RoleAssignmentPermissionRequirement requirement)
    {
        if (!context.User.Identities.Any(i => i.IsAuthenticated)) return;
        var access = services.GetService<IPermissionManagementAccess>();
        if (access is null) return;
        try
        {
            var (actor, actorId) = await access.RequireAuthenticatedActiveActorAsync();
            var capabilities = await access.EvaluateActorCapabilitiesAsync(actor, actorId);
            if (capabilities.CanReadCatalog || capabilities.HasManageGlobal) context.Succeed(requirement);
        }
        catch (RamshaErrorException error) when ((int)error.Status is 401 or 403) { }
    }
}
