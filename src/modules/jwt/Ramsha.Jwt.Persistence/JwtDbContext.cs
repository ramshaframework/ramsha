using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Jwt.Domain;

namespace Ramsha.Jwt.Persistence;

/// <summary>
/// Default Entity Framework Core DbContext for the JWT module.
/// </summary>
[ConnectionString(JwtDbContextConstants.ConnectionStringName)]
public class JwtDbContext(DbContextOptions<JwtDbContext> options)
    : RamshaEFDbContext<JwtDbContext>(options), IJwtDbContext
{
    /// <inheritdoc />
    public DbSet<RamshaRefreshToken> RefreshTokens { get; set; }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ConfigureJwt();
    }
}
