using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.Translations.Persistence;
using Ramsha.UnitOfWork.Abstractions;
using System.Linq.Expressions;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Caching;
using Ramsha.Localization;
using Ramsha.Localization.Abstractions;
using Ramsha.Translations.Domain;

namespace Ramsha.Tests;

public sealed class LocalizationEndpointTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ramsha-http-localization-" + Guid.NewGuid());
    private readonly List<TestServer> _servers = [];

    public LocalizationEndpointTests()
    {
        Write("Common", "ar", new() { ["Inherited"] = "مشترك", ["Greeting"] = "أساسي" });
        Write("Common", "en", new() { ["Inherited"] = "common", ["Greeting"] = "base" });
        Write("Ui", "ar", new() { ["Greeting"] = "مرحبًا {{name}}", ["Mixed.Key_one"] = "عنصر" });
        Write("Ui", "en", new() { ["Greeting"] = "Hello {{name}}", ["Mixed.Key_one"] = "item" });
        Write("Ui", "ar-YE", new() { ["Mixed.Key_one"] = "عنصر يمني" });
        Write("Backend", "en", new() { ["Secret"] = "not for the browser" });
    }

    [Theory]
    [InlineData("/api/localization/config")]
    [InlineData("/api/localization/resources/en/Ui")]
    public async Task Disabled_endpoints_return_404_even_without_localization_services(string path)
    {
        using var client = Server(_ => { }, localization: false).CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Enabled_endpoint_without_localization_returns_503_not_an_activation_failure()
    {
        using var client = Server(o => { o.Enabled = true; o.Configuration.AllowAnonymous = true; }, localization: false).CreateClient();
        using var response = await client.GetAsync("/api/localization/config");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Json_only_config_uses_configuration_provider_without_translations_module()
    {
        using var client = Server(Public).CreateClient();
        using var response = await client.GetAsync("/api/localization/config");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ar", json.RootElement.GetProperty("defaultCulture").GetString());
        var languages = json.RootElement.GetProperty("languages").EnumerateArray().ToArray();
        Assert.Equal(3, languages.Length);
        Assert.Equal("rtl", languages.Single(x => x.GetProperty("culture").GetString() == "ar").GetProperty("direction").GetString());
        Assert.Equal("ltr", languages.Single(x => x.GetProperty("culture").GetString() == "en").GetProperty("direction").GetString());
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Theory]
    [InlineData("ar", "مرحبًا {{name}}", "عنصر")]
    [InlineData("en", "Hello {{name}}", "item")]
    [InlineData("ar-YE", "مرحبًا {{name}}", "عنصر يمني")]
    public async Task Raw_resources_preserve_templates_keys_and_hierarchy(string culture, string greeting, string item)
    {
        using var client = Server(Public).CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        using var response = await client.GetAsync($"/api/localization/resources/{culture}/Ui");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(greeting, json.RootElement.GetProperty("Greeting").GetString());
        Assert.Equal(item, json.RootElement.GetProperty("Mixed.Key_one").GetString());
        Assert.True(json.RootElement.TryGetProperty("Inherited", out _));
        Assert.False(json.RootElement.TryGetProperty("value", out _));
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Theory]
    [InlineData("/api/localization/resources/en/Backend")]
    [InlineData("/api/localization/resources/en/Missing")]
    [InlineData("/api/localization/resources/en/ui")]
    [InlineData("/api/localization/resources/fr/Ui")]
    [InlineData("/api/localization/resources/not_a_culture!/Ui")]
    [InlineData("/api/localization/resources/en/NotRegistered")]
    public async Task Unlisted_missing_or_unsupported_resources_and_cultures_are_not_exposed(string path)
    {
        using var client = Server(o => { Public(o); o.Resources["NotRegistered"] = new() { AllowAnonymous = true }; }).CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Authentication_and_policies_are_applied_independently_to_config_and_resources()
    {
        using var client = Server(o =>
        {
            o.Enabled = true;
            o.Configuration.PolicyName = "read-localization";
            o.Resources["Ui"] = new() { PolicyName = "read-localization" };
        }).CreateClient();
        foreach (var path in new[] { "/api/localization/config", "/api/localization/resources/en/Ui" })
        {
            foreach (var (user, status) in new[] { ("", HttpStatusCode.Unauthorized), ("user", HttpStatusCode.Forbidden), ("reader", HttpStatusCode.OK) })
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, path);
                if (user.Length > 0) request.Headers.Add("X-Test-User", user);
                using var response = await client.SendAsync(request);
                Assert.Equal(status, response.StatusCode);
            }
        }
    }

    [Fact]
    public async Task Authentication_is_required_by_default_even_without_a_named_policy()
    {
        using var client = Server(o => { o.Enabled = true; o.Resources["Ui"] = new(); }).CreateClient();
        foreach (var path in new[] { "/api/localization/config", "/api/localization/resources/en/Ui" })
        {
            using var anonymous = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("X-Test-User", "user");
            using var authenticated = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, authenticated.StatusCode);
        }
    }

    [Fact]
    public async Task Public_resources_work_with_host_fallback_policy_but_do_not_bypass_named_policy()
    {
        using var client = Server(o =>
        {
            Public(o);
            o.Configuration.PolicyName = "read-localization";
        }).CreateClient();
        using var resources = await client.GetAsync("/api/localization/resources/en/Ui");
        Assert.Equal(HttpStatusCode.OK, resources.StatusCode);
        using var config = await client.GetAsync("/api/localization/config");
        Assert.Equal(HttpStatusCode.Unauthorized, config.StatusCode);
    }

    [Fact]
    public async Task Swapping_language_provider_changes_config_and_resource_access_on_subsequent_requests()
    {
        var provider = new MutableLanguages();
        using var client = Server(Public, services => services.AddSingleton<ILocalizationLanguagesProvider>(provider)).CreateClient();
        provider.Supported = [new("en", "English")];
        provider.Default = new("en", "English");
        using (var response = await client.GetAsync("/api/localization/config"))
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Single(json.RootElement.GetProperty("languages").EnumerateArray());
            Assert.Equal("en", json.RootElement.GetProperty("defaultCulture").GetString());
        }
        using (var disabled = await client.GetAsync("/api/localization/resources/ar/Ui"))
            Assert.Equal(HttpStatusCode.NotFound, disabled.StatusCode);
        provider.Supported = [new("ar", "العربية")];
        provider.Default = new("ar", "العربية");
        using var enabled = await client.GetAsync("/api/localization/resources/ar/Ui");
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
    }

    [Fact]
    public async Task Existing_translations_store_overrides_json_through_the_same_endpoint()
    {
        var text = new Translation("Greeting", "Ui", "en");
        text.SetValue("Database {{name}}");
        var repository = new Mock<ITranslationRepository>();
        repository.Setup(r => r.GetListAsync(It.IsAny<Expression<Func<Translation, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<Translation, object>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([text]);
        using var client = Server(Public, services =>
        {
            services.AddSingleton(repository.Object);
            services.AddTransient<TranslationsResourcesStore>();
            services.Configure<RamshaLocalizationOptions>(o => o.ResourcesStores.Add<TranslationsResourcesStore>());
        }).CreateClient();
        using var response = await client.GetAsync("/api/localization/resources/en/Ui");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Database {{name}}", json.RootElement.GetProperty("Greeting").GetString());
        Assert.Equal("common", json.RootElement.GetProperty("Inherited").GetString());
    }

    [Fact]
    public async Task Database_provider_and_store_work_with_production_repositories_without_changing_urls()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var db = new ReadContext(new DbContextOptionsBuilder<ReadContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Database.ExecuteSqlRaw("INSERT INTO RamshaLanguages (Culture, DisplayName, IsActive, IsDefault) VALUES ('ar', 'Arabic DB', 1, 1), ('en', 'English DB', 0, 0)");
        var text = new Translation("Greeting", "Ui", "ar");
        text.SetValue("قاعدة البيانات {{name}}");
        db.Translations.Add(text);
        db.SaveChanges();
        db.ChangeTracker.Clear();
        var context = new Mock<IDbContextProvider<ITranslationsDbContext>>();
        context.Setup(c => c.GetDbContextAsync()).ReturnsAsync(db);
        var work = new Mock<IUnitOfWorkManager>();
        work.SetupGet(w => w.Current).Returns(Mock.Of<IUnitOfWork>());
        using var client = Server(Public, services =>
        {
            services.AddSingleton(context.Object).AddSingleton(work.Object);
            services.AddSingleton<ITranslationRepository>(sp => new EfCoreTranslationRepository { ServiceProvider = sp });
            services.AddSingleton<ILanguageRepository>(sp => new EfCoreLanguageRepository { ServiceProvider = sp });
            services.AddTransient<ILocalizationLanguagesProvider, TranslationsLanguagesProvider>();
            services.AddTransient<TranslationsResourcesStore>();
            services.Configure<RamshaLocalizationOptions>(o => o.ResourcesStores.Add<TranslationsResourcesStore>());
        }).CreateClient();
        using (var response = await client.GetAsync("/api/localization/config"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("ar", json.RootElement.GetProperty("defaultCulture").GetString());
            Assert.Equal("Arabic DB", Assert.Single(json.RootElement.GetProperty("languages").EnumerateArray()).GetProperty("displayName").GetString());
        }
        using (var response = await client.GetAsync("/api/localization/resources/ar/Ui"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("قاعدة البيانات {{name}}", json.RootElement.GetProperty("Greeting").GetString());
        }
        using (var inactive = await client.GetAsync("/api/localization/resources/en/Ui"))
            Assert.Equal(HttpStatusCode.NotFound, inactive.StatusCode);
        db.Database.ExecuteSqlRaw("UPDATE RamshaLanguages SET IsActive = CASE WHEN Culture = 'en' THEN 1 ELSE 0 END, IsDefault = CASE WHEN Culture = 'en' THEN 1 ELSE 0 END");
        db.ChangeTracker.Clear();
        using var updated = await client.GetAsync("/api/localization/config");
        using var changed = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("en", changed.RootElement.GetProperty("defaultCulture").GetString());
    }

    [Fact]
    public async Task Empty_provider_falls_back_to_configured_languages_and_invalid_default_uses_supported_language()
    {
        var provider = new MutableLanguages { Supported = [], Default = null };
        var server = Server(Public, services => services.AddSingleton<ILocalizationLanguagesProvider>(provider));
        var reader = server.Services.GetRequiredService<IRamshaLocalizationReader>();
        var configuration = await reader.GetConfigurationAsync();
        Assert.Equal("ar", configuration.DefaultCulture);
        Assert.Equal(3, configuration.Languages.Count);
        provider.Supported = [new("en", "English"), new("en", "duplicate"), new("", "invalid")];
        provider.Default = new("ar", "not supported");
        configuration = await reader.GetConfigurationAsync();
        Assert.Single(configuration.Languages);
        Assert.Equal("en", configuration.DefaultCulture);
    }

    [Fact]
    public void Typed_exposure_uses_resource_name_and_keeps_authentication_as_default()
    {
        var options = new RamshaLocalizationEndpointOptions();
        Assert.False(options.Enabled);
        Assert.False(options.Configuration.AllowAnonymous);
        Assert.Same(options, options.ExposeResource<ExampleUi>());
        Assert.False(options.Resources["ExampleUi"].AllowAnonymous);
        options.ExposeResource<ExampleUi>(allowAnonymous: true, policyName: "extra-policy");
        Assert.Single(options.Resources);
        Assert.True(options.Resources["ExampleUi"].AllowAnonymous);
        Assert.Equal("extra-policy", options.Resources["ExampleUi"].PolicyName);
    }

    [ResourceName("ExampleUi")]
    private sealed class ExampleUi;

    private TestServer Server(Action<RamshaLocalizationEndpointOptions> configure,
        Action<IServiceCollection>? extra = null, bool localization = true)
    {
        var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddOptions<RamshaLocalizationEndpointOptions>().Configure(configure);
            services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("test", _ => { });
            services.AddAuthorization(o =>
            {
                o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
                o.AddPolicy("read-localization", p => p.RequireClaim("localization-reader", "true"));
            });
            services.AddControllers().AddApplicationPart(typeof(LocalizationController).Assembly).AddJsonOptions(o =>
            {
                // The new endpoints must not corrupt keys or their documented DTO casing.
                o.JsonSerializerOptions.PropertyNamingPolicy = null;
                o.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
            });
            if (localization)
            {
                services.AddRamshaLocalizationServices();
                services.Configure<RamshaLocalizationOptions>(o =>
                {
                    o.ResourcesPath = _root;
                    o.SupportedLanguages = [new("ar", "العربية"), new("en", "English"), new("ar-YE", "اليمن")];
                    o.DefaultLanguage = new("ar", "العربية");
                    o.Resources.Add("Common");
                    o.Resources.Add("Ui").Extend("Common");
                    o.Resources.Add("Backend");
                });
                var cache = new Mock<IRamshaCache>();
                cache.Setup(c => c.GetOrCreateAsync(It.IsAny<string>(),
                        It.IsAny<Func<CancellationToken, ValueTask<Dictionary<string, string>>>>(),
                        It.IsAny<RamshaCacheEntryOptions>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
                    .Returns((string _, Func<CancellationToken, ValueTask<Dictionary<string, string>>> factory,
                        RamshaCacheEntryOptions? _, IEnumerable<string>? _, CancellationToken ct) => factory(ct));
                services.AddSingleton(cache.Object);
            }
            extra?.Invoke(services);
        }).Configure(app =>
        {
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));
        _servers.Add(server);
        return server;
    }

    private static void Public(RamshaLocalizationEndpointOptions options)
    {
        options.Enabled = true;
        options.Configuration.AllowAnonymous = true;
        options.Resources["Ui"] = new() { AllowAnonymous = true };
    }

    private void Write(string resource, string culture, Dictionary<string, string> data)
    {
        var directory = Path.Combine(_root, resource);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, culture + ".json"), JsonSerializer.Serialize(data));
    }

    // Real SQLite repositories; only the context provider and ambient read UoW
    // are fixed, as in TranslationPagingTests.
    private sealed class ReadContext(DbContextOptions<ReadContext> options) : DbContext(options), ITranslationsDbContext
    {
        public IServiceProvider ServiceProvider { get; set; } = null!;
        public DbSet<Translation> Translations => Set<Translation>();
        public DbSet<Language> Languages => Set<Language>();
        public void Init(EfDbContextInitContext context) { }
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ConfigureTranslations();
    }

    private sealed class MutableLanguages : ILocalizationLanguagesProvider
    {
        public IReadOnlyList<LanguageInfo> Supported { get; set; } = [];
        public LanguageInfo? Default { get; set; }
        public Task<IReadOnlyList<LanguageInfo>> GetSupportedLanguagesAsync() => Task.FromResult(Supported);
        public Task<LanguageInfo?> GetDefaultLanguage() => Task.FromResult(Default);
    }

    public sealed class TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var user = Request.Headers["X-Test-User"].ToString();
            if (user.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user) };
            if (user == "reader") claims.Add(new("localization-reader", "true"));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(
                new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name)));
        }
    }

    public void Dispose()
    {
        foreach (var server in _servers) server.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }
}
