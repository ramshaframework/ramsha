using System.Text.Json.Serialization;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Payload returned after authenticating or refreshing a JWT session.
/// </summary>
public class RamshaJwtAuthResponse
{
    /// <summary>Gets or sets the authenticated user identifier.</summary>
    public string UserId { get; set; }

    /// <summary>Gets or sets the username.</summary>
    public string Username { get; set; }

    /// <summary>Gets or sets the user email address.</summary>
    public string Email { get; set; }

    /// <summary>Gets or sets the role names assigned to the user.</summary>
    public string[] Role { get; set; }

    /// <summary>Gets or sets whether the user's email is confirmed.</summary>
    public bool IsVerified { get; set; }

    /// <summary>Gets or sets the signed JWT access token.</summary>
    public string AccessToken { get; set; }

    /// <summary>Gets or sets the UTC expiration timestamp for the access token.</summary>
    public DateTime AccessTokenExpiration { get; set; }

    /// <summary>Gets or sets the UTC expiration timestamp for the refresh token.</summary>
    public DateTime RefreshTokenExpiration { get; set; }

    /// <summary>
    /// Gets or sets the refresh token to use on the next refresh request.
    /// Null unless <c>RamshaRefreshTokenOptions.ReturnRefreshTokenInResponse</c> is enabled.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RefreshToken { get; set; }
}
