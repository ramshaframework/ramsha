using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Ramsha.AspNetCore;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Domain;
using Ramsha.Jwt.Domain;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Generic API controller handling JWT authentication, refresh token rotation, and token revocation.
/// </summary>
[Area("account")]
[ControllerName("account")]
public class AccountController<TUser, TId, TJwtAuthRequest, TJwtRefreshRequest, TJwtAuthResponse>(
    UserManager<TUser> userManager,
    SignInManager<TUser> signInManager,
    RefreshTokenManager refreshTokenManager,
    IRefreshTokenRepository refreshTokenRepository,
    IOptionsSnapshot<RamshaJwTValidationOptions> jwtValidationOptions,
    IOptionsSnapshot<RamshaRefreshTokenOptions> refreshOptions,
    IRamshaCookieService cookieService,
    RefreshTokenGenerator refreshTokenGenerator,
    ILogger<AccountController<TUser, TId, TJwtAuthRequest, TJwtRefreshRequest, TJwtAuthResponse>>? logger = null)
    : RamshaApiController
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUserBase<TId>
    where TJwtAuthRequest : RamshaJwtAuthenticateRequest, new()
    where TJwtAuthResponse : RamshaJwtAuthResponse, new()
    where TJwtRefreshRequest : RamshaJwtRefreshRequest, new()
{
    /// <summary>Revokes a refresh token and optionally signs out the current session.</summary>
    [HttpDelete("revoke-token")]
    public virtual async Task<IActionResult> RevokeAsync(string? refreshToken = null, bool autoSignout = true)
    {
        refreshToken ??= GetRefreshTokenFromCookie();

        if (refreshToken is null)
        {
            LogRevocationRejected("MissingToken");
            return RamshaResult(RamshaResults.NotFound(message: "no refreshToken was send"));
        }

        if (RefreshTokenHash.IsHash(refreshToken))
        {
            LogRevocationRejected("InvalidTokenFormat");
            return RamshaResult(RamshaResults.NotFound(message: "the refreshToken not exist"));
        }

        var existRefreshToken = await refreshTokenRepository.FindByTokenAsync(refreshToken);
        if (existRefreshToken is null)
        {
            LogRevocationRejected("UnknownToken");
            return RamshaResult(RamshaResults.NotFound(message: "the refreshToken not exist"));
        }

        await refreshTokenManager.RevokeAsync(existRefreshToken);

        if (autoSignout)
        {
            await signInManager.SignOutAsync();
        }

        RemoveRefreshTokenFromCookie();
        return RamshaResult(RamshaResults.Success());
    }

    /// <summary>Issues a fresh JWT access token for a valid, active refresh token.</summary>
    [HttpPost("refresh-token")]
    [JwtAuthRateLimit(JwtAuthRateLimitOperation.Refresh)]
    public virtual async Task<ActionResult<TJwtAuthResponse>> RefreshAsync(TJwtRefreshRequest request)
    {
        request.RefreshToken ??= GetRefreshTokenFromCookie();

        if (request.RefreshToken is null)
        {
            LogRefreshRejected("MissingToken");
            return RamshaResult(RamshaResults.NotFound(message: "no refreshToken was send"));
        }

        if (RefreshTokenHash.IsHash(request.RefreshToken))
        {
            LogRefreshRejected("InvalidTokenFormat");
            return RamshaResult(RamshaResults.NotFound(message: "the token not exist"));
        }

        var existRefreshToken = await refreshTokenRepository.FindByTokenAsync(request.RefreshToken);

        if (existRefreshToken is null)
        {
            LogRefreshRejected("UnknownToken");
            return RamshaResult(RamshaResults.NotFound(message: "the token not exist"));
        }

        if (existRefreshToken.IsRevoked)
        {
            LogReplay();
            return RamshaResult(RamshaResults.Invalid(message: "the token is revoked"));
        }

        // Expiration ends the session; an expired token must never bootstrap a new one.
        if (existRefreshToken.IsExpired)
        {
            LogRefreshRejected("ExpiredToken");
            return RamshaResult(RamshaResults.Invalid(message: "the token is expired"));
        }

        var user = await userManager.FindByIdAsync(existRefreshToken.UserId);

        if (user is null)
        {
            LogRefreshRejected("MissingUser");
            return RamshaResult(RamshaResults.NotFound(message: "no user found for this token"));
        }

        if (!await CanRefreshAsync(user))
        {
            LogRefreshRejected("IneligibleUser");
            return RamshaResult(RamshaResults.Invalid(message: "the user is not allowed to sign in"));
        }

        // Always load current claims for the refresh token's owner. OldAccessToken is
        // retained in the request contract for compatibility, but is not trusted as
        // a source of identity or roles (even if its signature is valid).
        var claims = await GetClaimsAsync(user);
        var newAccessToken = GenerateAccessTokenFromClaims(claims);
        var rolesList = await userManager.GetRolesAsync(user).ConfigureAwait(false);

        var refreshTokenInfo = refreshTokenGenerator.Generate();
        var replacement = await refreshTokenManager.RotateAsync(
            existRefreshToken, refreshTokenInfo.Token, refreshTokenInfo.Expiration);
        if (replacement is null)
        {
            if (existRefreshToken.IsExpired) LogRefreshRejected("ExpiredToken");
            else LogReplay();
            return RamshaResult(RamshaResults.Invalid(message: "the token is revoked or expired"));
        }

        SetRefreshTokenCookie(replacement.Token, replacement.ExpiresOn);

        var response = MapResponseForRefresh(user, newAccessToken, replacement.Token, replacement.ExpiresOn, rolesList);
        ExposeRefreshToken(response, replacement.Token);
        return response;
    }

    private void LogLoginFailed(string reason)
        => logger?.LogWarning(JwtAuthSecurityEvents.LoginFailed, "JWT authentication failed ({Reason}).", reason);

    private void LogRefreshRejected(string reason)
        => logger?.LogWarning(JwtAuthSecurityEvents.RefreshRejected, "JWT refresh rejected ({Reason}).", reason);

    private void LogReplay()
        => logger?.LogWarning(JwtAuthSecurityEvents.RefreshTokenReplay, "JWT refresh token replay detected.");

    private void LogRevocationRejected(string reason)
        => logger?.LogWarning(JwtAuthSecurityEvents.RevocationRejected, "JWT refresh-token revocation rejected ({Reason}).", reason);

    /// <summary>Checks current sign-in eligibility and lockout before renewing a session.</summary>
    protected virtual async Task<bool> CanRefreshAsync(TUser user)
    {
        if (user.DeletionDate.HasValue || !await signInManager.CanSignInAsync(user))
        {
            return false;
        }

        if (userManager.SupportsUserLockout && await userManager.IsLockedOutAsync(user))
        {
            return false;
        }

        // Also honor persisted lockout when a custom store does not expose IUserLockoutStore.
        return !user.LockoutEnabled || user.LockoutEnd is null || user.LockoutEnd <= DateTimeOffset.UtcNow;
    }

    /// <summary>Deletes the refresh token HTTP-only cookie.</summary>
    protected virtual void RemoveRefreshTokenFromCookie()
    {
        cookieService.RemoveCookie(RamshaJwtAuthCookiesNames.RefreshToken);
    }

    /// <summary>Reads the refresh token from the incoming cookie, if present.</summary>
    protected virtual string? GetRefreshTokenFromCookie()
    {
        return cookieService.GetCookieValue(RamshaJwtAuthCookiesNames.RefreshToken);
    }

    /// <summary>Writes the refresh token into an HTTP-only cookie using configured cookie options.</summary>
    protected virtual void SetRefreshTokenCookie(string refreshToken, DateTime refreshTokenExpiration)
    {
        cookieService.SetCookieValue(
            RamshaJwtAuthCookiesNames.RefreshToken,
            refreshToken,
            new()
            {
                HttpOnly = true,
                Expires = refreshTokenExpiration.ToLocalTime(),
                SameSite = refreshOptions.Value.CookieOptions.SameSite,
                Secure = refreshOptions.Value.CookieOptions.Secure,
            });
    }

    /// <summary>Authenticates user credentials and returns a signed access token plus refresh cookie.</summary>
    [HttpPost("authenticate")]
    [JwtAuthRateLimit(JwtAuthRateLimitOperation.Authenticate)]
    public virtual async Task<ActionResult<TJwtAuthResponse>> AuthenticateAsync(TJwtAuthRequest request)
    {
        var user = await userManager.FindByNameAsync(request.UserName);
        if (user == null)
        {
            LogLoginFailed("UnknownUser");
            return RamshaResult(RamshaResults.Invalid(message: "Bad credentials"));
        }

        var userId = user.Id.ToString();
        var result = await signInManager.PasswordSignInAsync(user.UserName, request.Password, false, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            var reason = result.IsLockedOut ? "LockedOut" : result.IsNotAllowed ? "NotAllowed" :
                result.RequiresTwoFactor ? "TwoFactorRequired" : "InvalidCredentials";
            LogLoginFailed(reason);
            return RamshaResult(RamshaResults.Invalid(message: "Bad credentials"));
        }

        var rolesList = await userManager.GetRolesAsync(user).ConfigureAwait(false);
        var accessToken = await GenerateJwtTokenFromUser(user);

        var refreshTokenInfo = refreshTokenGenerator.Generate();
        var refreshToken = await refreshTokenManager.CreateAsync(userId, refreshTokenInfo.Token, refreshTokenInfo.Expiration);
        SetRefreshTokenCookie(refreshToken.Token, refreshToken.ExpiresOn);

        var response = MapResponseForAuthenticate(user, request, accessToken, refreshToken.ExpiresOn, rolesList);
        ExposeRefreshToken(response, refreshToken.Token);
        return response;
    }

    /// <summary>
    /// Copies the refresh token into the response only when explicitly enabled; by default the
    /// HTTP-only cookie is the sole browser-accessible token channel.
    /// </summary>
    private void ExposeRefreshToken(TJwtAuthResponse response, string refreshToken)
    {
        if (refreshOptions.Value.ReturnRefreshTokenInResponse)
        {
            response.RefreshToken = refreshToken;
        }
    }

    /// <summary>Maps refreshed token data into the response DTO.</summary>
    protected virtual TJwtAuthResponse MapResponseForRefresh(
        TUser user,
        string accessToken,
        string refreshToken,
        DateTime refreshTokenExpiration,
        IEnumerable<string> roles)
    {
        return new TJwtAuthResponse
        {
            UserId = user.Id.ToString(),
            AccessToken = accessToken,
            Email = user.Email,
            Username = user.UserName,
            Role = roles.ToArray(),
            IsVerified = user.EmailConfirmed,
            AccessTokenExpiration = DateTime.UtcNow.Add(jwtValidationOptions.Value.AccessTokenExpiration),
            RefreshTokenExpiration = refreshTokenExpiration
        };
    }

    /// <summary>Maps authentication token data into the response DTO.</summary>
    protected virtual TJwtAuthResponse MapResponseForAuthenticate(
        TUser user,
        TJwtAuthRequest request,
        string accessToken,
        DateTime refreshTokenExpiration,
        IEnumerable<string> roles)
    {
        return new TJwtAuthResponse
        {
            UserId = user.Id.ToString(),
            AccessToken = accessToken,
            Email = user.Email,
            Username = user.UserName,
            Role = roles.ToArray(),
            IsVerified = user.EmailConfirmed,
            AccessTokenExpiration = DateTime.UtcNow.Add(jwtValidationOptions.Value.AccessTokenExpiration),
            RefreshTokenExpiration = refreshTokenExpiration
        };
    }

    /// <summary>Extracts a <see cref="ClaimsPrincipal"/> from an expired HMAC-SHA256 JWT token.</summary>
    protected virtual ClaimsPrincipal GetPrincipalFromExpiredToken(string token)
    {
        jwtValidationOptions.Value.Validate();
        var tokenValidationParameters = new TokenValidationParameters
        {
            ValidateAudience = true,
            ValidAudience = jwtValidationOptions.Value.Audience,
            ValidateIssuer = true,
            ValidIssuer = jwtValidationOptions.Value.Issuer,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtValidationOptions.Value.SecurityKey)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = false
        };
        var tokenHandler = new JwtSecurityTokenHandler();
        var principal = tokenHandler.ValidateToken(token, tokenValidationParameters, out var securityToken);
        var jwtSecurityToken = securityToken as JwtSecurityToken;
        if (jwtSecurityToken == null || !jwtSecurityToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
        {
            throw new SecurityTokenException("Invalid token");
        }

        return principal;
    }

    /// <summary>Signs a new JWT access token containing the supplied claims.</summary>
    protected virtual string GenerateAccessTokenFromClaims(IEnumerable<Claim> claims)
    {
        jwtValidationOptions.Value.Validate();
        var secretKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtValidationOptions.Value.SecurityKey));
        var signinCredentials = new SigningCredentials(secretKey, SecurityAlgorithms.HmacSha256);
        var tokeOptions = new JwtSecurityToken(
            issuer: jwtValidationOptions.Value.Issuer,
            audience: jwtValidationOptions.Value.Audience,
            claims: claims,
            expires: DateTime.UtcNow.Add(jwtValidationOptions.Value.AccessTokenExpiration),
            signingCredentials: signinCredentials);

        var tokenString = new JwtSecurityTokenHandler().WriteToken(tokeOptions);
        return tokenString;
    }

    /// <summary>Issues a fresh signed access token using the user's existing security stamp.</summary>
    protected virtual async Task<string> GenerateJwtTokenFromUser(TUser user)
    {
        var claims = await GetClaimsAsync(user);
        return GenerateAccessTokenFromClaims(claims);
    }

    /// <summary>Loads current claims for <paramref name="user"/> from the sign-in claims factory.</summary>
    protected virtual async Task<IList<Claim>> GetClaimsAsync(TUser user)
    {
        var result = await signInManager.ClaimsFactory.CreateAsync(user);
        return result.Claims.ToList();
    }
}
