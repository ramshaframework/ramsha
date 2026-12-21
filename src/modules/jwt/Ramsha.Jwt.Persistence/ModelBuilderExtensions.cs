using Microsoft.EntityFrameworkCore;
using Ramsha.Jwt.Domain;

namespace Ramsha.Jwt.Persistence;

/// <summary>
/// EF Core model configuration extensions for the JWT module.
/// </summary>
public static class ModelBuilderExtensions
{
    /// <summary>Maps JWT module entities and tables onto <paramref name="modelBuilder"/>.</summary>
    public static ModelBuilder ConfigureJwt(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RamshaRefreshToken>(entity =>
        {
            entity.ToTable("RamshaRefreshTokens");
        });

        return modelBuilder;
    }
}
