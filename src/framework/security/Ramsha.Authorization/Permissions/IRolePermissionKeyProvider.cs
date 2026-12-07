using System.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>Returns the R assignment keys effective for this principal. Replace in a host to
/// use stable role IDs or scoped memberships. Never combine unscoped claims with scoped results.</summary>
public interface IRolePermissionKeyProvider
{
    Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal);
}
