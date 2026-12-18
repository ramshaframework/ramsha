using System.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>Returns global R assignment keys for this principal, effective in every scope.
/// Organization-scoped memberships are evaluated independently by RC/RCB resolvers.</summary>
public interface IRolePermissionKeyProvider
{
    Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal);
}
