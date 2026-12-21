using System.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>
/// Evaluates whether the current or specified principal has been granted a given permission.
/// </summary>
public interface IPermissionChecker
{
    /// <summary>
    /// Checks whether the ambient principal is assigned the specified permission.
    /// </summary>
    /// <param name="name">The permission name.</param>
    Task<bool> IsAssignedAsync(string name);

    /// <summary>
    /// Checks whether <paramref name="claimsPrincipal"/> is assigned <paramref name="permissionName"/>.
    /// </summary>
    /// <param name="claimsPrincipal">The principal to evaluate.</param>
    /// <param name="permissionName">The permission name.</param>
    Task<bool> IsAssignedAsync(ClaimsPrincipal? claimsPrincipal, string permissionName);
}
