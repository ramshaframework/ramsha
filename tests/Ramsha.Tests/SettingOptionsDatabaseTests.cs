using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Tests;

public sealed partial class SettingsTests
{
    [Fact]
    public async Task Real_database_catalog_filters_target_before_paging_and_validates_current_enabled_state()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var authorizer = new Mock<ISettingManagementAuthorizer>();
        authorizer.Setup(x => x.AuthorizeAsync(It.IsAny<SettingManagementResource>()))
            .ReturnsAsync(new SettingManagementAccess(true));
        using var database = new Database(authorizer: authorizer.Object, configure: services =>
        {
            services.AddDbContext<WarehouseCatalogDb>(o => o.UseSqlite(connection));
            services.AddSettingOptionsProvider<DatabaseWarehouseOptions>();
        });
        database.Services.GetRequiredService<IOptions<SettingsManagementOptions>>().Value.ManagerResolvers.Add(typeof(ExampleCompanyManagerResolver));
        var catalog = database.Services.GetRequiredService<WarehouseCatalogDb>();
        await catalog.Database.EnsureCreatedAsync();
        var first = new WarehouseChoice { Id = Guid.NewGuid(), CompanyKey = "a", Name = "Main" };
        var last = new WarehouseChoice { Id = Guid.NewGuid(), CompanyKey = "a", Name = "Remote" };
        var other = new WarehouseChoice { Id = Guid.NewGuid(), CompanyKey = "b", Name = "Other" };
        catalog.AddRange(first, last, other);
        await catalog.SaveChangesAsync();
        var definition = Choice<Guid?>("Inventory:DatabaseWarehouse", null, o => o.UseProvider<DatabaseWarehouseOptions>());
        definition.Providers = ["Company"];
        database.Definitions.Add(definition); database.SignIn("delegated-admin");
        var app = database.Services.GetRequiredService<ISettingsService>();
        var page = await app.GetOptionsAsync(definition.Name, "Company", " A ", take: 1);
        Assert.True(page.HasMore); Assert.Equal(first.Id, Assert.Single(page.Items).Value.GetGuid());
        // Valid selection is not on the loaded page. Validation uses exact lookup.
        await app.SetAsync(definition.Name, Value(JsonSerializer.Serialize(last.Id), "Company", "a"));
        Assert.Equal(last.Id, await database.Manager.GetValueAsync<Guid?>(definition.Name, "Company", "a"));
        await Error(400, () => app.SetAsync(definition.Name, Value(JsonSerializer.Serialize(other.Id), "Company", "a")));
        last.IsEnabled = false; await catalog.SaveChangesAsync();
        var disabled = Assert.Single(await app.LookupOptionsAsync(definition.Name, "Company", "a", [JsonSerializer.SerializeToElement(last.Id)]));
        Assert.False(disabled.IsEnabled); Assert.False(disabled.IsStale); Assert.Equal("Remote", disabled.DisplayName);
        await Error(400, () => app.SetAsync(definition.Name, Value(JsonSerializer.Serialize(last.Id), "Company", "a")));
        catalog.Remove(last); await catalog.SaveChangesAsync();
        Assert.True(Assert.Single(await app.LookupOptionsAsync(definition.Name, "Company", "a", [JsonSerializer.SerializeToElement(last.Id)])).IsStale);
        Assert.Equal(last.Id, await database.Manager.GetValueAsync<Guid?>(definition.Name, "Company", "a"));
        await app.DeleteAsync(definition.Name, "Company", "a");
    }

    public sealed class WarehouseChoice
    {
        public Guid Id { get; set; }
        public string CompanyKey { get; set; } = "";
        public string Name { get; set; } = "";
        public bool IsEnabled { get; set; } = true;
    }

    public sealed class WarehouseCatalogDb(DbContextOptions<WarehouseCatalogDb> options) : DbContext(options)
    {
        public DbSet<WarehouseChoice> Warehouses => Set<WarehouseChoice>();
    }

    public sealed class DatabaseWarehouseOptions(WarehouseCatalogDb db) : ISettingOptionsProvider
    {
        private IQueryable<WarehouseChoice> Target(SettingOptionsContext context)
            => db.Warehouses.AsNoTracking().Where(x => x.CompanyKey == context.ProviderKey);

        public async Task<SettingOptionsPage> GetOptionsAsync(SettingOptionsContext context, SettingOptionsQuery query,
            CancellationToken cancellationToken = default)
        {
            var target = Target(context);
            if (!string.IsNullOrEmpty(query.Search)) target = target.Where(x => x.Name.Contains(query.Search));
            var rows = await target.OrderBy(x => x.Name).ThenBy(x => x.Id)
                .Skip(query.Skip).Take(query.Take + 1).ToListAsync(cancellationToken);
            return new(rows.Take(query.Take).Select(Option).ToArray(), rows.Count > query.Take);
        }

        public async Task<IReadOnlyList<SettingOption>> GetByValuesAsync(SettingOptionsContext context,
            IReadOnlyList<JsonElement> values, CancellationToken cancellationToken = default)
        {
            var ids = values.Select(x => x.GetGuid()).ToArray();
            var rows = await Target(context).Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
            return rows.Select(Option).ToArray();
        }

        private static SettingOption Option(WarehouseChoice row) => new(row.Id, row.Name, IsEnabled: row.IsEnabled);
    }
}
