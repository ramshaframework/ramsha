using System.Security.Claims;

namespace Ramsha.Security.Users;

/// <summary>
/// Exposes identity information and claims for the currently authenticated user.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Gets the current user's identifier claim value, or <see langword="null"/> if absent.</summary>
    string? Id { get; }

    /// <summary>Gets the current user's username claim value, or <see langword="null"/> if absent.</summary>
    string? Username { get; }

    /// <summary>Gets the current user's email claim value, or <see langword="null"/> if absent.</summary>
    string? Email { get; }

    /// <summary>Returns the first claim matching <paramref name="claimType"/>, or <see langword="null"/>.</summary>
    Claim? FindClaim(string claimType);

    /// <summary>Returns all claims matching <paramref name="claimType"/>.</summary>
    Claim[] GetClaims(string claimType);

    /// <summary>Returns all claims attached to the current principal.</summary>
    Claim[] GetAllClaims();

    /// <summary>Returns distinct role names held by the current user.</summary>
    string[] GetRoles();

    /// <summary>Returns <see langword="true"/> if the current principal represents an authenticated user with an ID.</summary>
    bool IsAuthenticated();

    /// <summary>Checks whether the current user belongs to the specified role.</summary>
    bool IsInRole(string roleName);
}
