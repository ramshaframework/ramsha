using Ramsha.Common.Domain;

namespace Ramsha.Jwt.Domain;

/// <summary>
/// Domain manager for issuing and revoking <see cref="RamshaRefreshToken"/> records.
/// </summary>
public class RefreshTokenManager(IRefreshTokenRepository repository) : RamshaDomainManager
{
    /// <summary>Marks <paramref name="refreshToken"/> as revoked using the current UTC time.</summary>
    public Task RevokeAsync(RamshaRefreshToken refreshToken) => RevokeAsync(refreshToken, default);

    /// <summary>Persists revocation of an active token without requiring a caller-owned unit of work.</summary>
    public async Task RevokeAsync(RamshaRefreshToken refreshToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(refreshToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (refreshToken.IsRevoked)
        {
            return;
        }

        await repository.RevokeAsync(refreshToken, cancellationToken);
        if (!refreshToken.IsRevoked)
        {
            refreshToken.RevokedOn = DateTime.UtcNow;
        }
    }

    /// <summary>Creates and persists a new refresh token for <paramref name="userId"/>.</summary>
    public async Task<RamshaRefreshToken> CreateAsync(string userId, string token, DateTime tokenExpired)
    {
        var refreshToken = NewToken(userId, token, tokenExpired);
        await repository.AddAsync(refreshToken);
        return refreshToken;
    }

    /// <summary>Atomically replaces an active token; returns null when it has expired or was already consumed.</summary>
    public async Task<RamshaRefreshToken?> RotateAsync(
        RamshaRefreshToken current, string token, DateTime tokenExpired, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(current);
        cancellationToken.ThrowIfCancellationRequested();
        if (!current.IsActive || current.Matches(token))
        {
            return null;
        }

        var replacement = NewToken(current.UserId, token, tokenExpired);
        if (!await repository.RotateAsync(current, replacement, cancellationToken))
        {
            return null;
        }

        if (!current.IsRevoked)
        {
            current.RevokedOn = DateTime.UtcNow;
        }

        return replacement;
    }

    private static RamshaRefreshToken NewToken(string userId, string token, DateTime tokenExpired)
    {
        var refreshToken = new RamshaRefreshToken
        {
            ExpiresOn = tokenExpired,
            CreatedOn = DateTime.UtcNow,
            UserId = userId
        };
        refreshToken.SetIssuedToken(token);
        return refreshToken;
    }
}
