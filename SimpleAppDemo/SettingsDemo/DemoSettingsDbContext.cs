using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Persistence;

namespace SimpleAppDemo.SettingsDemo;

// Put the connection name on the concrete type: the EF context provider resolves it there.
// This deliberately leaves AppDbContext and its existing migrations/data untouched.
[ConnectionString(SettingsManagementDbContextConstants.ConnectionStringName)]
public class DemoSettingsDbContext(DbContextOptions<DemoSettingsDbContext> options)
    : RamshaEFDbContext<DemoSettingsDbContext>(options), ISettingsManagementDbContext
{
    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ConfigureSettingsManagement();
    }
}
