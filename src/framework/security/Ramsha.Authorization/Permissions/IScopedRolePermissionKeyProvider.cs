using System.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>Additional R role names effective only in the current organization scope.
/// This source never replaces global roles and must validate user liveness and scope access.</summary>
public interface IScopedRolePermissionKeyProvider
{
    Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal);
}

/// <summary>No scoped roles unless an integration explicitly provides them.</summary>
public sealed class DefaultScopedRolePermissionKeyProvider : IScopedRolePermissionKeyProvider
{
    public Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal)
        => Task.FromResult<IReadOnlyList<string>>([]);
}
