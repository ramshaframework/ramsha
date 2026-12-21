using Ramsha.Common.Domain;

namespace Ramsha.Jwt.Domain;

/// <summary>
/// Domain manager for issuing and revoking <see cref="RamshaRefreshToken"/> records.
/// </summary>
public class RefreshTokenManager(IRefreshTokenRepository repository) : RamshaDomainManager
{
    /// <summary>Marks <paramref name="refreshToken"/> as revoked using the current UTC time.</summary>
    public Task RevokeAsync(RamshaRefreshToken refreshToken)
    {
        refreshToken.RevokedOn = DateTime.UtcNow;
        return Task.CompletedTask;
    }

    /// <summary>Creates and persists a new refresh token for <paramref name="userId"/>.</summary>
    public async Task<RamshaRefreshToken> CreateAsync(string userId, string token, DateTime tokenExpired)
    {
        var refreshToken = new RamshaRefreshToken
        {
            Token = token,
            ExpiresOn = tokenExpired,
            CreatedOn = DateTime.UtcNow,
            UserId = userId
        };

        await repository.AddAsync(refreshToken);

        return refreshToken;
    }
}
