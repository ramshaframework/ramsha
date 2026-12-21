using Microsoft.AspNetCore.Authorization;

namespace Ramsha.Authorization;

/// <summary>
/// Authorization requirement representing a named Ramsha permission.
/// </summary>
/// <param name="permission">The required permission name.</param>
public class PermissionAuthorizationRequirement(string permission) : IAuthorizationRequirement
{
    /// <summary>
    /// Gets the name of the required permission.
    /// </summary>
    public string Permission { get; } = permission;
}
