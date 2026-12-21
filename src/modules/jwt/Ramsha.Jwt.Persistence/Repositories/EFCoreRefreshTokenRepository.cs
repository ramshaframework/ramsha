using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.Jwt.Domain;

namespace Ramsha.Jwt.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IRefreshTokenRepository"/>.
/// </summary>
public class EFCoreRefreshTokenRepository : EFCoreRepository<IJwtDbContext, RamshaRefreshToken, long>, IRefreshTokenRepository
{
    /// <inheritdoc />
    public async Task<List<RamshaRefreshToken>> GetAllActiveForUser(string userId)
    {
        return await UnitOfWork(async () =>
        {
            var dbContext = await GetDbContextAsync();
            return await dbContext.RefreshTokens
                .Where(x => x.UserId == userId && x.RevokedOn == null && x.ExpiresOn > DateTime.UtcNow)
                .ToListAsync();
        });
    }
}
