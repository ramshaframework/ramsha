using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.Persistence;

public static class ModelBuilderExtensions
{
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
