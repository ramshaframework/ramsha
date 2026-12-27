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
            entity.Property(x => x.Token).HasField("_token").UsePropertyAccessMode(PropertyAccessMode.Field)
                .HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.Token).IsUnique();
            entity.HasIndex(x => x.ExpiresOn);
            entity.HasIndex(x => x.RevokedOn);
            entity.Ignore(x => x.IsTokenHashed);
            entity.Property(x => x.RevokedOn).IsConcurrencyToken();
        });

        return modelBuilder;
    }
}
