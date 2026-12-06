using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.EntityFrameworkCore;
using Ramsha.Security.Claims;
using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Persistence;
using Ramsha.UnitOfWork;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed class SettingsTests
{
    [Fact]
    public async Task Root_group_definitions_and_value_types_are_supported()
    {
        var services = new ServiceCollection().AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSettingsServices();
        services.AddTransient<Definitions>();
        services.Configure<RamshaSettingsOptions>(o => { o.DefinitionProviders.Clear(); o.DefinitionProviders.Add<Definitions>(); });
        using var provider = services.BuildServiceProvider();
        var store = provider.GetRequiredService<ISettingDefinitionStore>();
        Assert.Equal(3, (await store.GetAllAsync()).Count);
        Assert.NotNull(await store.FindAsync("Root"));
        Assert.True(await provider.GetRequiredService<ISettingResolver>().ResolveAsync<bool>("Enabled"));
        Assert.Equal(25, await provider.GetRequiredService<ISettingResolver>().ResolveAsync<int>("Limit"));
    }

    public class Definitions : ISettingDefinitionProvider
    {
        public void Define(ISettingDefinitionContext context)
        {
            context.Setting("Root", "root");
            context.Group("General", group =>
            {
                group.Setting("Enabled", true);
                group.Setting("Limit", 25);
            });
        }
    }

    [Fact]
    public async Task Definition_discovery_also_populates_the_options_list()
    {
        RamshaAssemblyHelpers.LoadSolutionDlls();
        var services = new ServiceCollection().AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSettingsServices();
        using var provider = services.BuildServiceProvider();
        Assert.Contains(typeof(Definitions), provider.GetRequiredService<IOptions<RamshaSettingsOptions>>().Value.DefinitionProviders);
        Assert.NotNull(await provider.GetRequiredService<ISettingDefinitionStore>().FindAsync("Root"));
    }

    [Fact]
    public void Group_provider_defaults_apply_to_empty_lists_but_preserve_explicit_restrictions()
    {
        var context = new SettingDefinitionContext();
        context.Group("General", group =>
        {
            group.Setting("One", true);
            group.Setting("Two", 1).Providers(["M"]);
        }).Providers(["G", "U"]);
        var definitions = context.Groups["General"].SettingDefinitions;
        Assert.Equal(new[] { "G", "U" }, definitions[0].Providers);
        Assert.Equal(new[] { "M" }, definitions[1].Providers);
    }

    [Fact]
    public async Task Runtime_uses_user_global_configuration_default_and_preserves_false_zero_empty()
    {
        using var database = new Database(new Dictionary<string, string?> { ["Number"] = "42" });
        var resolver = database.Services.GetRequiredService<ISettingResolver>();
        Assert.True(await resolver.ResolveAsync<bool>("Flag"));
        Assert.Equal(42, await resolver.ResolveAsync<int>("Number"));
        Assert.Equal("ar", await resolver.ResolveAsync<string>("Language"));
        await database.Manager.SetAsync("Flag", false, "G", null);
        Assert.False(await resolver.ResolveAsync<bool>("Flag"));
        await database.Manager.SetAsync("Number", 0, "G", null);
        Assert.Equal(0, await resolver.ResolveAsync<int>("Number"));
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        await database.Manager.SetAsync<string>("Language", "", "U", "alice");
        Assert.Equal("en", await resolver.ResolveAsync<string>("Language")); // Anonymous cannot use U.
        database.SignIn("alice");
        Assert.Equal("", await resolver.ResolveAsync<string>("Language"));
        await database.Manager.DeleteAsync("Language", "U", null);
        Assert.Equal("en", await resolver.ResolveAsync<string>("Language"));
        await database.Manager.DeleteAsync("Number", "G", null);
        Assert.Equal(42, await resolver.ResolveAsync<int>("Number"));
        Assert.Equal(10, await database.Manager.GetValueAsync<int>("Number", "U", null));
        Assert.True(await database.Manager.GetValueAsync<bool>("Flag", "U", null));
    }

    [Theory]
    [InlineData("Language", "\"en\"", "\"fr\"")]
    [InlineData("Flag", "true", "false")]
    [InlineData("Number", "1", "0")]
    [InlineData("Object", "{\"A\":1,\"B\":2}", "{\"A\":3}")]
    public async Task Json_updates_replace_not_merge_and_are_persisted_without_http(string name, string first, string second)
    {
        using var database = new Database();
        await database.Manager.SetAsync(name, first, "G", null);
        await database.Manager.SetAsync(name, second, "G", null);
        using var context = database.Open();
        var stored = await context.Settings.SingleAsync(x => x.Name == name);
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(second).RootElement, JsonDocument.Parse(stored.Value!).RootElement));
    }

    [Fact]
    public async Task Replace_false_type_validation_reset_and_provider_restrictions_are_enforced()
    {
        using var database = new Database();
        await database.Manager.SetAsync("Number", 5, "G", null);
        await database.Manager.SetAsync("Number", 9, "G", null, replaceExist: false);
        await database.Manager.SetAsync("Number", "12", "G", null, replaceExist: false);
        Assert.Equal(5, await database.Manager.GetValueAsync<int>("Number", "G", null));
        await Error(400, () => database.Manager.SetAsync("Number", "\"invalid\"", "G", null));
        await Error(400, () => database.Manager.SetAsync("Number", true, "G", null));
        await Error(400, () => database.Manager.SetAsync("Static", "\"no\"", "G", null));
        await Error(400, () => database.Manager.DeleteAsync("Static", "G", null));
        await Error(400, () => database.Manager.GetAllAsync("Missing", null));
        await Error(400, () => database.Manager.GetValueAsync("Language", "G", "unexpected"));
        await database.Manager.SetAsync("Number", (string?)null, "G", null);
        Assert.Equal(10, await database.Manager.GetValueAsync<int>("Number", "G", null));
        using var context = database.Open();
        Assert.False(await context.Settings.AnyAsync(x => x.Name == "Number"));
    }

    [Fact]
    public async Task A_failed_outer_unit_of_work_rolls_back_the_complete_mutation()
    {
        using var database = new Database();
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        var work = database.Services.GetRequiredService<IUnitOfWorkManager>();
        using (var outer = work.Begin(new UnitOfWorkOptions { IsTransactional = true }))
        {
            await database.Manager.SetAsync<string>("Language", "fr", "G", null);
            await outer.RollbackAsync();
        }
        Assert.Equal("en", await database.Manager.GetValueAsync<string>("Language", "G", null));
    }

    [Fact]
    public async Task Every_application_operation_enforces_authentication_scope_and_self_editability()
    {
        using var database = new Database();
        var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(401, () => app.GetAllAsync("G", null));
        await Error(401, () => app.GetValueAsync("Language", "U", "alice"));
        await Error(401, () => app.SetAsync("Language", Value("\"en\"", "U", "alice")));
        await Error(401, () => app.DeleteAsync("Language", "U", "alice"));
        database.SignIn("alice");
        await app.SetAsync("Language", Value("\"en\"", "U", null));
        Assert.Equal("en", await app.GetValueAsync("Language", "U", null));
        Assert.Single(await app.GetAllAsync("U", null));
        await Error(403, () => app.GetAllAsync("U", "bob"));
        await Error(403, () => app.GetValueAsync("Language", "U", "bob"));
        await Error(403, () => app.SetAsync("Language", Value("\"fr\"", "U", "bob")));
        await Error(403, () => app.DeleteAsync("Language", "U", "bob"));
        await Error(403, () => app.GetAllAsync("G", null));
        await Error(403, () => app.SetAsync("Flag", Value("true", "U", null)));
        await app.DeleteAsync("Language", "U", null);
        Assert.Equal("ar", await app.GetValueAsync("Language", "U", null));
        database.SignIn("admin", admin: true);
        await app.SetAsync("Language", Value("\"fr\"", "U", "bob"));
        Assert.Equal("fr", await app.GetValueAsync("Language", "U", "bob"));
        Assert.Equal("fr", (await app.GetAllAsync("U", "bob")).Single(s => s.Name == "Language").Value);
        await app.DeleteAsync("Language", "U", "bob");
        Assert.Equal("ar", await app.GetValueAsync("Language", "U", "bob"));
    }

    [Fact]
    public async Task Secrets_are_protected_at_rest_write_only_in_application_and_never_in_client_projection()
    {
        using var database = new Database();
        database.SignIn("admin", admin: true);
        var app = database.Services.GetRequiredService<ISettingsService>();
        await app.SetAsync("Secret", Value("\"smtp-password\"", "G", null));
        using (var context = database.Open())
        {
            var raw = (await context.Settings.SingleAsync(x => x.Name == "Secret")).Value!;
            Assert.StartsWith("ramsha-protected:v1:", raw);
            Assert.DoesNotContain("smtp-password", raw);
        }
        Assert.Equal("smtp-password", await database.Services.GetRequiredService<ISettingResolver>().ResolveAsync<string>("Secret"));
        Assert.Null(await app.GetValueAsync("Secret", "G", null));
        var secret = (await app.GetAllAsync("G", null)).Single(s => s.Name == "Secret");
        Assert.True(secret.IsSecret);
        Assert.Null(secret.Value);
        var client = await database.Services.GetRequiredService<IClientSettingsReader>().GetAsync();
        Assert.Single(client);
        Assert.Equal("ar", client["Language"]);
        Assert.False(client.ContainsKey("Secret"));
        Assert.Equal("smtp-password", await new PersistSettingStore(database.Store).GetValueAsync(
            database.Definitions.Single(d => d.Name == "Secret"), "G", ""));
    }

    [Fact]
    public async Task Database_has_unique_scope_identity_and_detects_stale_updates()
    {
        using var database = new Database();
        await database.Manager.SetAsync<string>("Language", "en", "G", null);
        using (var context = database.Open())
        {
            context.Settings.Add(new Setting { Name = "Language", ProviderName = "G", ProviderKey = "", Value = "\"fr\"" });
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
        using var first = database.Open();
        using var second = database.Open();
        var one = await first.Settings.SingleAsync();
        var two = await second.Settings.SingleAsync();
        one.Value = "\"fr\""; one.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        await first.SaveChangesAsync();
        two.Value = "\"de\""; two.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    private static SetSettingInfo Value(string json, string provider, string? key)
        => new() { SettingValue = JsonDocument.Parse(json).RootElement.Clone(), ProviderName = provider, ProviderKey = key };
    private static async Task Error(int status, Func<Task> action)
        => Assert.Equal(status, (int)(await Assert.ThrowsAsync<RamshaErrorException>(action)).Status);

    private sealed class Database : IDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private ClaimsPrincipal principal = new();
        public ServiceProvider Services { get; }
        public List<SettingDefinition> Definitions { get; } = [
            SettingDefinition.Create("Language", "ar"), SettingDefinition.Create("Flag", true),
            SettingDefinition.Create("Number", 10), SettingDefinition.Create<Dictionary<string, int>>("Object"),
            SettingDefinition.Create<string>("Secret"), SettingDefinition.Create("Static", "static")];
        public ISettingManager Manager => Services.GetRequiredService<ISettingManager>();
        public ISettingManagerStore Store => Services.GetRequiredService<ISettingManagerStore>();
        public Database(Dictionary<string, string?>? configuration = null)
        {
            connection.Open();
            Definitions[0].IsUserEditable = true;
            Definitions[0].IsVisibleToClients = true;
            Definitions.Single(d => d.Name == "Secret").IsEncrypted = true;
            Definitions.Single(d => d.Name == "Static").Providers = ["M"];
            var definitions = new Mock<ISettingDefinitionStore>();
            definitions.Setup(d => d.FindAsync(It.IsAny<string>())).Returns((string name) => Task.FromResult(Definitions.SingleOrDefault(d => d.Name == name)));
            definitions.Setup(d => d.GetAllAsync()).ReturnsAsync(Definitions);
            var user = new Mock<ICurrentUser>();
            user.SetupGet(u => u.Id).Returns(() => principal.FindFirstValue(ClaimTypes.NameIdentifier));
            user.Setup(u => u.IsAuthenticated()).Returns(() => principal.Identity?.IsAuthenticated == true);
            var accessor = new Mock<IPrincipalAccessor>();
            accessor.SetupGet(p => p.Principal).Returns(() => principal);
            var services = new ServiceCollection().AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(configuration ?? []).Build());
            services.AddSettingsServices();
            services.AddSettingsManagementDomainServices();
            services.AddAuthorization(SettingsAuthorizationPolicies.Configure);
            services.AddSingleton(definitions.Object).AddSingleton(user.Object).AddSingleton(accessor.Object);
            services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
            services.AddTransient<UserSettingManagerResolver>().AddTransient<GlobalSettingManagerResolver>();
            services.AddTransient<ISettingsService, SettingsService>();
            services.AddSingleton<ICurrentUnitOfWork, CurrentUnitOfWork>();
            services.AddScoped<Ramsha.UnitOfWork.UnitOfWork>();
            services.AddScoped<IUnitOfWorkManager, UnitOfWorkManager>();
            services.AddDbContext<Context>(o => o.UseSqlite(connection));
            services.AddTransient<IDbContextProvider<ISettingsManagementDbContext>, ContextProvider>();
            services.AddTransient<ISettingRepository>(sp => new EFSettingRepository { ServiceProvider = sp });
            Services = services.BuildServiceProvider();
            using var context = Open(); context.Database.EnsureCreated();
        }
        public void SignIn(string id, bool admin = false)
        {
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, id) };
            if (admin) claims.Add(new(SettingsAuthorizationPolicies.ManagementClaim, "true"));
            principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }
        public Context Open() => new(new DbContextOptionsBuilder<Context>().UseSqlite(connection).Options);
        public void Dispose() { Services.Dispose(); connection.Dispose(); }
    }

    private sealed class ContextProvider(IUnitOfWorkManager work) : IDbContextProvider<ISettingsManagementDbContext>
    {
        public Task<ISettingsManagementDbContext> GetDbContextAsync()
        {
            var unit = work.Current ?? throw new InvalidOperationException("Missing unit of work.");
            if (unit.FindDatabaseApi("settings") is EfCoreDatabaseApi existing)
                return Task.FromResult((ISettingsManagementDbContext)existing.DbContext);
            var context = unit.ServiceProvider.GetRequiredService<Context>();
            unit.AddDatabaseApi("settings", new EfCoreDatabaseApi(context));
            if (unit.Options.IsTransactional)
                unit.AddTransactionApi("settings", new EfCoreTransactionApi(context.Database.BeginTransaction()));
            return Task.FromResult<ISettingsManagementDbContext>(context);
        }
    }

    private sealed class Context(DbContextOptions<Context> options) : RamshaEFDbContext<Context>(options), ISettingsManagementDbContext
    {
        public DbSet<Setting> Settings => Set<Setting>();
        protected override void OnModelCreating(ModelBuilder builder) { base.OnModelCreating(builder); builder.ConfigureSettingsManagement(); }
    }
}
