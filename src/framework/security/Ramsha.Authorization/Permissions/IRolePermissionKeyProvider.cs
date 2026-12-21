using System.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>
/// Returns global <c>R</c> assignment keys for this principal, effective in every scope.
/// Organization-scoped memberships are evaluated independently by <c>RC</c>/<c>RCB</c> resolvers.
/// </summary>
public interface IRolePermissionKeyProvider
{
    /// <summary>
    /// Extracts distinct role permission lookup keys from <paramref name="principal"/>.
    /// </summary>
    /// <param name="principal">The authenticated claims principal.</param>
    Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal);
}
