using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.Persistence;

/// <summary>
/// EF Core database context contract for persisted settings.
/// </summary>
[ConnectionString(SettingsManagementDbContextConstants.ConnectionStringName)]
public interface ISettingsManagementDbContext : IRamshaEFDbContext
{
    /// <summary>Gets the settings entity set.</summary>
    DbSet<Setting> Settings { get; }
}

/// <summary>
/// EF Core database context persisting scoped <see cref="Setting"/> overrides.
/// </summary>
public class SettingsManagementDbContext(
    DbContextOptions<SettingsManagementDbContext> options)
    : RamshaEFDbContext<SettingsManagementDbContext>(options), ISettingsManagementDbContext
{
    /// <inheritdoc />
    public DbSet<Setting> Settings { get; set; }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ConfigureSettingsManagement();
    }
}
