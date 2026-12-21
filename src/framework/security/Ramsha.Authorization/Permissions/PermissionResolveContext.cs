using System.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>
/// Context passed to <see cref="IPermissionValueResolver.ResolveAsync"/> containing the permission and principal.
/// </summary>
public class PermissionResolveContext
{
    /// <summary>
    /// Gets the permission definition being evaluated.
    /// </summary>
    public PermissionDefinition Permission { get; }

    /// <summary>
    /// Gets the authenticated principal being checked, or <see langword="null"/>.
    /// </summary>
    public ClaimsPrincipal? Principal { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionResolveContext"/>.
    /// </summary>
    /// <param name="permission">The permission definition being evaluated.</param>
    /// <param name="principal">The authenticated principal being checked.</param>
    public PermissionResolveContext(
        PermissionDefinition permission,
        ClaimsPrincipal? principal)
    {
        Permission = permission;
        Principal = principal;
    }
}
