using Microsoft.AspNetCore.Authorization;

namespace Ramsha.Authorization;

/// <summary>
/// ASP.NET Core <see cref="AuthorizationHandler{TRequirement}"/> that evaluates
/// <see cref="PermissionAuthorizationRequirement"/> via <see cref="IPermissionChecker"/>.
/// </summary>
/// <param name="permissionChecker">The permission checker used to evaluate assignments.</param>
public class PermissionAuthorizationHandler(IPermissionChecker permissionChecker)
    : AuthorizationHandler<PermissionAuthorizationRequirement>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionAuthorizationRequirement requirement)
    {
        if (context.User.Identities.Any(identity => identity.IsAuthenticated)
            && await permissionChecker.IsAssignedAsync(context.User, requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
