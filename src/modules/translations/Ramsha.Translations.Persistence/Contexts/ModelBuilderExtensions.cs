using Microsoft.EntityFrameworkCore;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Persistence;

/// <summary>
/// EF Core model configuration helpers for translation module tables and indexes.
/// </summary>
public static class ModelBuilderExtensions
{
    /// <summary>Configures table mappings and unique constraints for <see cref="Translation"/> and <see cref="Language"/>.</summary>
    public static ModelBuilder ConfigureTranslations(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Translation>(entity =>
        {
            entity.ToTable("RamshaTranslations");

            entity.HasIndex(x => new { x.Key, x.ResourceName, x.Culture })
                .IsUnique();
        });

        modelBuilder.Entity<Language>(entity =>
        {
            entity.ToTable("RamshaLanguages");
            entity.HasIndex(x => x.Culture).IsUnique();
        });

        return modelBuilder;
    }
}
