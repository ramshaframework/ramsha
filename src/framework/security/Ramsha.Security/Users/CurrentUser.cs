using System.Security.Claims;
using System.Security.Principal;
using Ramsha.Security.Claims;

namespace Ramsha.Security.Users;

/// <summary>
/// Default <see cref="ICurrentUser"/> implementation reading claims from <see cref="IPrincipalAccessor"/>.
/// </summary>
/// <param name="accessor">Accessor providing the ambient <see cref="ClaimsPrincipal"/>.</param>
public class CurrentUser(IPrincipalAccessor accessor) : ICurrentUser
{
    /// <inheritdoc />
    public string? Id => accessor.Principal.FindUserId();

    /// <inheritdoc />
    public string? Username => accessor.Principal.FindUsername();

    /// <inheritdoc />
    public string? Email => accessor.Principal.FindEmail();

    /// <inheritdoc />
    public string[] GetRoles() => accessor.Principal.GetRoles();

    /// <inheritdoc />
    public bool IsAuthenticated() => Id is not null;

    /// <inheritdoc />
    public bool IsInRole(string roleName) => accessor.Principal.HasRole(roleName);

    /// <inheritdoc />
    public Claim? FindClaim(string claimType) => accessor.Principal?.FindFirst(claimType);

    /// <inheritdoc />
    public Claim[] GetClaims(string claimType) => accessor.Principal.FindClaims(claimType);

    /// <inheritdoc />
    public Claim[] GetAllClaims() => [.. accessor.Principal?.Claims ?? []];
}
