using Microsoft.EntityFrameworkCore;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.Persistence;

/// <summary>
/// EF Core model configuration helpers for the settings management table and indexes.
/// </summary>
public static class ModelBuilderExtensions
{
    /// <summary>Configures column lengths, concurrency token, and unique composite index for <see cref="Setting"/>.</summary>
    public static ModelBuilder ConfigureSettingsManagement(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Setting>(entity =>
        {
            entity.ToTable("Settings");
            entity.Property(x => x.Name).HasMaxLength(192).IsRequired();
            entity.Property(x => x.ProviderName).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ProviderKey).HasMaxLength(192).IsRequired().HasDefaultValue(string.Empty);
            entity.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken().IsRequired();
            entity.HasIndex(x => new { x.Name, x.ProviderName, x.ProviderKey }).IsUnique();
        });
        return modelBuilder;
    }
}
