using System.Security.Claims;
using Ramsha.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>
/// Default <c>R</c> keys are role claim VALUES (normally role names with ASP.NET Identity),
/// not implicitly role IDs. Only authenticated identities contribute roles.
/// </summary>
public sealed class ClaimsRolePermissionKeyProvider : IRolePermissionKeyProvider
{
    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetRoleKeysAsync(ClaimsPrincipal principal)
        => Task.FromResult<IReadOnlyList<string>>(
            principal.Identities
                .Where(i => i.IsAuthenticated)
                .SelectMany(i => i.Claims.Where(c => c.Type == i.RoleClaimType || c.Type == RamshaClaimsTypes.Role))
                .Select(c => c.Value)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct(StringComparer.Ordinal)
                .ToArray());
}
