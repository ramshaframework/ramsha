using System.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>Returns global R assignment keys for this principal, effective in every scope.
/// Organization-scoped memberships belong to IScopedRolePermissionKeyProvider instead.</summary>
public interface IRolePermissionKeyProvider
{
    Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal);
}
