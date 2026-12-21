using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Jwt.Domain;

namespace Ramsha.Jwt.Persistence;

/// <summary>
/// DbContext contract exposing refresh token persistence.
/// </summary>
[ConnectionString(JwtDbContextConstants.ConnectionStringName)]
public interface IJwtDbContext : IRamshaEFDbContext
{
    /// <summary>Gets the refresh tokens entity set.</summary>
    DbSet<RamshaRefreshToken> RefreshTokens { get; }
}
