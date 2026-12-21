using Ramsha.Common.Domain;

namespace Ramsha.Jwt.Domain;

/// <summary>
/// Repository contract for querying and persisting <see cref="RamshaRefreshToken"/> records.
/// </summary>
public interface IRefreshTokenRepository : IRepository<RamshaRefreshToken, long>
{
    /// <summary>Returns all active (unrevoked, unexpired) refresh tokens belonging to <paramref name="userId"/>.</summary>
    Task<List<RamshaRefreshToken>> GetAllActiveForUser(string userId);
}
