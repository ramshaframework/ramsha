using Microsoft.Extensions.Logging;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>Stable security event identifiers for JWT authentication telemetry.</summary>
public static class JwtAuthSecurityEvents
{
    /// <summary>Authentication failed.</summary>
    public static readonly EventId LoginFailed = new(1001, "JwtLoginFailed");

    /// <summary>A refresh request was rejected.</summary>
    public static readonly EventId RefreshRejected = new(1002, "JwtRefreshRejected");

    /// <summary>A revoked or concurrently consumed refresh token was replayed.</summary>
    public static readonly EventId RefreshTokenReplay = new(1003, "JwtRefreshTokenReplay");

    /// <summary>A login or refresh request exceeded its rate limit.</summary>
    public static readonly EventId RateLimited = new(1004, "JwtRateLimited");

    /// <summary>A refresh-token revocation request was rejected.</summary>
    public static readonly EventId RevocationRejected = new(1005, "JwtRevocationRejected");
}
