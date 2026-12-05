using System.Net;
using Microsoft.AspNetCore.Authentication;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Localization;
using Ramsha.Translations.Api;
using Ramsha.Translations.Application;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;
using Ramsha.Translations.Persistence;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

// Keep the production repository/query/projection/HTTP path real. Only the
// context provider and ambient UoW are fixed for this read-only SQLite fixture.
public sealed class TranslationPagingTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly PagingContext _db;
    private readonly TestServer _server;
    private EfCoreTranslationRepository Repository => (EfCoreTranslationRepository)_server.Services.GetRequiredService<ITranslationRepository>();

    public TranslationPagingTests()
    {
        _connection.Open();
        _db = new(new DbContextOptionsBuilder<PagingContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        for (var i = 1; i <= 5; i++)
        {
            var text = new Translation($"Key{i}", "App", i <= 3 ? "ar" : "en");
            text.SetValue($"Value{i}");
            _db.Translations.Add(text);
        }
        _db.SaveChanges();
        _db.Database.ExecuteSqlRaw("INSERT INTO RamshaLanguages (Culture, DisplayName, IsActive, IsDefault) VALUES ('ar', 'Arabic', 1, 1)");
        _db.ChangeTracker.Clear();
        var contextProvider = new Mock<IDbContextProvider<ITranslationsDbContext>>();
        contextProvider.Setup(p => p.GetDbContextAsync()).ReturnsAsync(_db);
        var workManager = new Mock<IUnitOfWorkManager>();
        workManager.SetupGet(m => m.Current).Returns(Mock.Of<IUnitOfWork>());
        _server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(contextProvider.Object).AddSingleton(workManager.Object);
            services.AddSingleton<ITranslationRepository>(sp => new EfCoreTranslationRepository { ServiceProvider = sp });
            services.AddSingleton<ILanguageRepository>(sp => new EfCoreLanguageRepository { ServiceProvider = sp });
            services.AddSingleton<IResourcesDefinitionsProvider>(Mock.Of<IResourcesDefinitionsProvider>());
            services.AddSingleton<TranslationsManager>(sp => new TranslationsManager(
                sp.GetRequiredService<ITranslationRepository>(), sp.GetRequiredService<ILanguageRepository>(),
                sp.GetRequiredService<IResourcesDefinitionsProvider>()) { ServiceProvider = sp });
            services.AddSingleton<LanguageManager>(sp => new LanguageManager(sp.GetRequiredService<ILanguageRepository>()) { ServiceProvider = sp });
            services.AddSingleton<ITranslationsService, TranslationsService>();
            services.AddSingleton<ILanguagesService, LanguagesService>();
            services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TranslationAuthorizationTests.TestAuthentication>("test", _ => { });
            services.AddAuthorization(TranslationsAuthorizationPolicies.Configure);
            services.AddControllers().AddApplicationPart(typeof(TranslationsController).Assembly);
        }).Configure(app =>
        {
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    [InlineData(4, 0)]
    public async Task Translation_paged_endpoint_returns_dtos_and_total_header(int page, int expectedCount)
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        using var response = await client.GetAsync($"/api/translations?PageSize=2&PageNumber={page}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = (await response.Content.ReadFromJsonAsync<List<TranslationDto>>())!;
        Assert.Equal(expectedCount, items.Count);
        Assert.All(items, item =>
        {
            Assert.StartsWith("Key", item.Key);
            Assert.StartsWith("Value", item.Value);
            Assert.Equal("App", item.ResourceName);
        });
        var info = JsonSerializer.Deserialize<RamshaPagedInfo>(Assert.Single(response.Headers.GetValues("PagedInfo")),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(5, info.Total);
        Assert.Equal(2, info.PageSize);
        Assert.Equal(page, info.PageNumber);
    }

    [Fact]
    public async Task Languages_paged_endpoint_uses_the_same_query_path()
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        var languages = (await client.GetFromJsonAsync<List<LanguageDto>>("/api/languages?PageSize=10&PageNumber=1"))!;
        var language = Assert.Single(languages);
        Assert.Equal("ar", language.Culture);
        Assert.True(language.IsActive);
        Assert.True(language.IsDefault);
    }

    [Fact]
    public async Task GetQueryAsync_returns_the_context_set_without_recursion()
    {
        var query = await Repository.GetQueryAsync();
        Assert.Equal(5, await query.CountAsync());
        Assert.Equal(3, await query.CountAsync(t => t.Culture == "ar"));
    }

    [Fact]
    public async Task Entity_and_filtered_paging_share_the_fixed_query_path()
    {
        var entities = await Repository.GetPagedAsync(new PaginationParams(2, 1));
        Assert.Equal(2, entities.Value.Count);
        Assert.Equal(5, entities.PagedInfo.Total);
        var filtered = await Repository.GetPagedAsync(new PaginationParams(2, 2), t => t.Culture == "ar");
        Assert.Single(filtered.Value);
        Assert.All(filtered.Value, t => Assert.Equal("ar", t.Culture));
        Assert.Equal(3, filtered.PagedInfo.Total);
    }

    [Fact]
    public async Task Projected_filtered_paging_returns_correct_total_and_mapping()
    {
        var result = await Repository.GetPagedAsync(new PaginationParams(2, 2), t => t.ToDto(), t => t.Culture == "ar");
        Assert.Equal(3, result.PagedInfo.Total);
        Assert.Equal("ar", Assert.Single(result.Value).Culture);
    }

    [Fact]
    public async Task Specification_queries_and_paging_do_not_recurse()
    {
        var spec = new PageSpecification<Translation, TranslationDto>(new(2, 2));
        spec.Query.Where(t => t.Culture == "ar").OrderBy(t => t.Id).Select(t => t.ToDto());
        var result = await Repository.GetPagedAsync(spec);
        Assert.Equal(3, result.PagedInfo.Total);
        Assert.Single(result.Value);
        Assert.Equal("ar", result.Value[0].Culture);
        var criteria = new Specification<Translation>();
        criteria.Query.Where(t => t.Culture == "en");
        Assert.Equal(2, (await Repository.ReadOnlyListAsync(criteria)).Count);
        Assert.Equal(2, await Repository.CountAsync(criteria));
    }

    private sealed class PagingContext(DbContextOptions<PagingContext> options) : DbContext(options), ITranslationsDbContext
    {
        public IServiceProvider ServiceProvider { get; set; } = null!;
        public DbSet<Translation> Translations => Set<Translation>();
        public DbSet<Language> Languages => Set<Language>();
        public void Init(EfDbContextInitContext context) { }
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ConfigureTranslations();
    }

    public void Dispose()
    {
        _server.Dispose();
        _db.Dispose();
        _connection.Dispose();
    }
}
