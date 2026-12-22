using Microsoft.EntityFrameworkCore;
using Ramsha.Permissions.Domain;

namespace Ramsha.Permissions.Persistence;

/// <summary>
/// EF Core model configuration extensions for permission tables and indexes.
/// </summary>
public static class ModelBuilderExtensions
{
    /// <summary>Configures entity mappings for <see cref="Permission"/> and <see cref="PermissionAuditLog"/>.</summary>
    public static ModelBuilder ConfigurePermissions(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Permission>(entity =>
        {
            entity.ToTable("Permissions");
            entity.Property(x => x.IsDenied).HasDefaultValue(false);
            entity.HasKey(x => x.Id);
        });

        modelBuilder.Entity<PermissionAuditLog>(entity =>
        {
            entity.ToTable("PermissionAuditLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Operation).HasMaxLength(150).IsRequired();
            entity.Property(x => x.ActorUserName).HasMaxLength(256);
            entity.Property(x => x.ProviderName).HasMaxLength(20);
            entity.Property(x => x.ProviderKey).HasMaxLength(1000);
            entity.Property(x => x.TargetRoleName).HasMaxLength(256);
            entity.Property(x => x.ErrorCode).HasMaxLength(150);
            entity.Property(x => x.ErrorMessage).HasMaxLength(2000);
            entity.HasIndex(x => x.TimestampUtc);
            entity.HasIndex(x => new { x.CompanyId, x.BranchId, x.TimestampUtc });
        });

        return modelBuilder;
    }
}
