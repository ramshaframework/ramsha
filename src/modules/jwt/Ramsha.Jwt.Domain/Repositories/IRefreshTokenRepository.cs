using Ramsha.Common.Domain;

namespace Ramsha.Jwt.Domain;

/// <summary>
/// Repository contract for querying and persisting <see cref="RamshaRefreshToken"/> records.
/// </summary>
public interface IRefreshTokenRepository : IRepository<RamshaRefreshToken, long>
{
    /// <summary>Returns all active (unrevoked, unexpired) refresh tokens belonging to <paramref name="userId"/>.</summary>
    Task<List<RamshaRefreshToken>> GetAllActiveForUser(string userId);

    /// <summary>Finds a token by its presented bearer value, checking digests before legacy plaintext.</summary>
    async Task<RamshaRefreshToken?> FindByTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(token) || RefreshTokenHash.IsHash(token))
        {
            return null;
        }

        var hash = RefreshTokenHash.Hash(token);
        return await FindAsync(x => x.Token == hash, cancellationToken: cancellationToken)
            ?? await FindAsync(x => x.Token == token, cancellationToken: cancellationToken);
    }

    /// <summary>Upgrades at most <paramref name="batchSize"/> legacy plaintext rows to digests; returns the number changed.</summary>
    Task<int> UpgradeLegacyTokensAsync(int batchSize, CancellationToken cancellationToken = default) => Task.FromResult(0);

    /// <summary>Removes at most <paramref name="batchSize"/> rows expired or revoked at or before <paramref name="cutoff"/>.</summary>
    Task<int> CleanupAsync(DateTime cutoff, int batchSize, CancellationToken cancellationToken = default) => Task.FromResult(0);

    /// <summary>Persists revocation of an active token, including detached instances when supported.</summary>
    /// <remarks>Existing custom repositories may rely on their unit of work to persist the entity mutation.</remarks>
    Task RevokeAsync(RamshaRefreshToken token, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Atomically revokes <paramref name="current"/> and adds <paramref name="replacement"/>; returns false if the current token is no longer active.</summary>
    /// <remarks>Implementations must override this operation to provide atomic replay protection.</remarks>
    Task<bool> RotateAsync(RamshaRefreshToken current, RamshaRefreshToken replacement, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("The refresh token repository must implement atomic rotation.");
}
