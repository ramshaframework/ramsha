namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Newly generated refresh token value and its UTC expiration timestamp.
/// </summary>
public record RefreshTokenInfo(string Token, DateTime Expiration);
