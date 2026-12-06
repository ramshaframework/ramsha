using Ramsha.Translations.Api;
using System.Globalization;
using Microsoft.AspNetCore.Localization;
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
    [InlineData("/api/app-localization?cultureName=en")]
    [InlineData("/api/app-localization/resources/en/Ui")]
    [InlineData("/api/app-config")]
    [InlineData("/api/app-localization/resources?culture=en")]
    public async Task Disabled_endpoints_return_404_even_without_localization_services(string path)
    {
        using var client = Server(_ => { }, localization: false).CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public void Client_read_routes_are_owned_by_only_configuration_and_localization_controllers()
    {
        using var server = Server(Public);
        var actions = server.Services.GetRequiredService<Microsoft.AspNetCore.Mvc.Infrastructure.IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()
            .Where(a => a.ControllerTypeInfo.Assembly == typeof(ApplicationLocalizationController).Assembly).ToArray();
        Assert.Equal(new[] { typeof(ApplicationConfigurationController), typeof(ApplicationLocalizationController) },
            actions.Select(a => a.ControllerTypeInfo.AsType()).Distinct().OrderBy(t => t.Name).ToArray());
        var routes = actions.ToDictionary(a => a.AttributeRouteInfo!.Template!, a => a.ControllerTypeInfo.AsType());
        foreach (var route in new[] { "api/app-localization", "api/app-localization/resources", "api/app-localization/resources/{culture}/{resourceName}" })
            Assert.Equal(typeof(ApplicationLocalizationController), routes[route]);
        Assert.Equal(typeof(ApplicationConfigurationController), routes["api/app-config"]);
        Assert.Equal(4, actions.Length);
        Assert.All(actions, action => Assert.Equal(new[] { "GET" },
            action.ActionConstraints!.OfType<Microsoft.AspNetCore.Mvc.ActionConstraints.HttpMethodActionConstraint>().Single().HttpMethods.ToArray()));
    }

    [Fact]
    public async Task Enabled_endpoint_without_localization_returns_503_not_an_activation_failure()
    {
        using var client = Server(o => { o.Enabled = true; o.ConfigAccess.AllowAnonymous = true; }, EnableApplicationConfiguration, localization: false).CreateClient();
        using var response = await client.GetAsync("/api/app-config");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Json_only_config_uses_configuration_provider_without_translations_module()
    {
        using var client = Server(Public, EnableApplicationConfiguration).CreateClient();
        using var response = await client.GetAsync("/api/app-config");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ar", json.RootElement.GetProperty("localization").GetProperty("defaultCulture").GetString());
        var languages = json.RootElement.GetProperty("localization").GetProperty("languages").EnumerateArray().ToArray();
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
        using var response = await client.GetAsync($"/api/app-localization/resources/{culture}/Ui");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(greeting, json.RootElement.GetProperty("Greeting").GetString());
        Assert.Equal(item, json.RootElement.GetProperty("Mixed.Key_one").GetString());
        Assert.True(json.RootElement.TryGetProperty("Inherited", out _));
        Assert.False(json.RootElement.TryGetProperty("value", out _));
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Theory]
    [InlineData("/api/app-localization/resources/en/Backend")]
    [InlineData("/api/app-localization/resources/en/Missing")]
    [InlineData("/api/app-localization/resources/en/ui")]
    [InlineData("/api/app-localization/resources/fr/Ui")]
    [InlineData("/api/app-localization/resources/not_a_culture!/Ui")]
    [InlineData("/api/app-localization/resources/en/NotRegistered")]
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
            o.ConfigAccess.PolicyName = "read-localization";
            o.Resources["Ui"] = new() { PolicyName = "read-localization" };
        }).CreateClient();
        foreach (var path in new[] { "/api/app-localization?cultureName=en", "/api/app-localization/resources/en/Ui" })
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
    public async Task Authentication_can_be_required_explicitly_without_a_named_policy()
    {
        using var client = Server(o =>
        {
            o.Enabled = true;
            o.ConfigAccess.AllowAnonymous = false;
            o.Resources["Ui"] = new() { AllowAnonymous = false };
        }, services => services.Configure<RamshaApplicationConfigurationOptions>(o =>
        {
            o.Enabled = true;
            o.Access.AllowAnonymous = false;
        })).CreateClient();
        foreach (var path in new[] { "/api/app-config", "/api/app-localization?cultureName=en",
            "/api/app-localization/resources/en/Ui", "/api/app-localization/resources?culture=en&resourceNames=Ui" })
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
            o.ConfigAccess.PolicyName = "read-localization";
        }).CreateClient();
        using var resources = await client.GetAsync("/api/app-localization/resources/en/Ui");
        Assert.Equal(HttpStatusCode.OK, resources.StatusCode);
        using var config = await client.GetAsync("/api/app-localization?cultureName=en");
        Assert.Equal(HttpStatusCode.Unauthorized, config.StatusCode);
    }

    [Fact]
    public async Task Swapping_language_provider_changes_config_and_resource_access_on_subsequent_requests()
    {
        var provider = new MutableLanguages();
        using var client = Server(Public, services =>
        {
            EnableApplicationConfiguration(services);
            services.AddSingleton<ILocalizationLanguagesProvider>(provider);
        }).CreateClient();
        provider.Supported = [new("en", "English")];
        provider.Default = new("en", "English");
        using (var response = await client.GetAsync("/api/app-config"))
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Single(json.RootElement.GetProperty("localization").GetProperty("languages").EnumerateArray());
            Assert.Equal("en", json.RootElement.GetProperty("localization").GetProperty("defaultCulture").GetString());
        }
        using (var disabled = await client.GetAsync("/api/app-localization/resources/ar/Ui"))
            Assert.Equal(HttpStatusCode.NotFound, disabled.StatusCode);
        provider.Supported = [new("ar", "العربية")];
        provider.Default = new("ar", "العربية");
        using var enabled = await client.GetAsync("/api/app-localization/resources/ar/Ui");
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
        using var response = await client.GetAsync("/api/app-localization/resources/en/Ui");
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
            EnableApplicationConfiguration(services);
            services.AddSingleton(context.Object).AddSingleton(work.Object);
            services.AddSingleton<ITranslationRepository>(sp => new EfCoreTranslationRepository { ServiceProvider = sp });
            services.AddSingleton<ILanguageRepository>(sp => new EfCoreLanguageRepository { ServiceProvider = sp });
            services.AddTransient<ILocalizationLanguagesProvider, TranslationsLanguagesProvider>();
            services.AddTransient<TranslationsResourcesStore>();
            services.Configure<RamshaLocalizationOptions>(o => o.ResourcesStores.Add<TranslationsResourcesStore>());
        }).CreateClient();
        using (var response = await client.GetAsync("/api/app-config"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("ar", json.RootElement.GetProperty("localization").GetProperty("defaultCulture").GetString());
            Assert.Equal("Arabic DB", Assert.Single(json.RootElement.GetProperty("localization").GetProperty("languages").EnumerateArray()).GetProperty("displayName").GetString());
        }
        using (var response = await client.GetAsync("/api/app-localization/resources/ar/Ui"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("قاعدة البيانات {{name}}", json.RootElement.GetProperty("Greeting").GetString());
        }
        using (var bootstrap = await client.GetAsync("/api/app-config?culture=ar&includeLocalizationResources=true"))
        {
            Assert.Equal(HttpStatusCode.OK, bootstrap.StatusCode);
            using var json = JsonDocument.Parse(await bootstrap.Content.ReadAsStringAsync());
            var section = json.RootElement.GetProperty("localization");
            Assert.Equal("ar", section.GetProperty("currentCulture").GetProperty("culture").GetString());
            Assert.Equal("قاعدة البيانات {{name}}", section.GetProperty("resources").GetProperty("Ui").GetProperty("texts").GetProperty("Greeting").GetString());
        }
        using (var batch = await client.GetAsync("/api/app-localization/resources?culture=ar&resourceNames=Ui"))
        {
            Assert.Equal(HttpStatusCode.OK, batch.StatusCode);
            using var json = JsonDocument.Parse(await batch.Content.ReadAsStringAsync());
            Assert.Equal("قاعدة البيانات {{name}}", json.RootElement.GetProperty("resources").GetProperty("Ui").GetProperty("Greeting").GetString());
        }
        using (var inactive = await client.GetAsync("/api/app-localization/resources/en/Ui"))
            Assert.Equal(HttpStatusCode.NotFound, inactive.StatusCode);
        db.Database.ExecuteSqlRaw("UPDATE RamshaLanguages SET IsActive = CASE WHEN Culture = 'en' THEN 1 ELSE 0 END, IsDefault = CASE WHEN Culture = 'en' THEN 1 ELSE 0 END");
        db.ChangeTracker.Clear();
        using var updated = await client.GetAsync("/api/app-config");
        using var changed = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("en", changed.RootElement.GetProperty("localization").GetProperty("defaultCulture").GetString());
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
    public void Typed_exposure_is_public_by_default_and_can_require_authentication()
    {
        var options = new RamshaLocalizationEndpointOptions();
        Assert.False(options.Enabled);
        Assert.True(options.ConfigAccess.AllowAnonymous);
        Assert.Same(options, options.ExposeResource<ExampleUi>());
        Assert.True(options.Resources["ExampleUi"].AllowAnonymous);
        options.ExposeResource<ExampleUi>(allowAnonymous: false, policyName: "extra-policy");
        Assert.Single(options.Resources);
        Assert.False(options.Resources["ExampleUi"].AllowAnonymous);
        Assert.Equal("extra-policy", options.Resources["ExampleUi"].PolicyName);
    }

    [ResourceName("ExampleUi")]
    private sealed class ExampleUi;

    [Fact]
    public async Task Application_configuration_has_its_own_opt_in_and_optional_localization_section()
    {
        using var disabled = Server(Public).CreateClient();
        using (var response = await disabled.GetAsync("/api/app-config"))
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var client = Server(_ => { }, EnableApplicationConfiguration, localization: false).CreateClient();
        using var empty = await client.GetAsync("/api/app-config");
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        using var json = JsonDocument.Parse(await empty.Content.ReadAsStringAsync());
        Assert.False(json.RootElement.TryGetProperty("localization", out _));
    }

    [Theory]
    [InlineData("/api/app-config?culture=fr", true, HttpStatusCode.NotFound)]
    [InlineData("/api/app-config?culture=not_a_culture!", true, HttpStatusCode.NotFound)]
    [InlineData("/api/app-config", false, HttpStatusCode.ServiceUnavailable)]
    public async Task Bootstrap_reports_invalid_cultures_and_missing_localization(
        string path, bool localization, HttpStatusCode expected)
    {
        using var client = Server(Public, EnableApplicationConfiguration, localization).CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Bootstrap_lists_only_authorized_registered_resources_and_can_include_texts()
    {
        using var client = Server(o =>
        {
            Public(o);
            o.Resources["Backend"] = new() { PolicyName = "read-localization" };
            o.Resources["NotRegistered"] = new() { AllowAnonymous = true };
        }, EnableApplicationConfiguration).CreateClient();
        foreach (var include in new[] { false, true })
        {
            using var response = await client.GetAsync($"/api/app-config?culture=en&includeLocalizationResources={include}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl!.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var localization = json.RootElement.GetProperty("localization");
            Assert.Equal("ar", localization.GetProperty("defaultCulture").GetString());
            Assert.Equal("en", localization.GetProperty("currentCulture").GetProperty("culture").GetString());
            var resources = localization.GetProperty("resources");
            Assert.Single(resources.EnumerateObject());
            var ui = resources.GetProperty("Ui");
            Assert.Empty(ui.GetProperty("baseResources").EnumerateArray()); // Common is not exposed.
            Assert.Equal(include, ui.TryGetProperty("texts", out var texts));
            if (include) Assert.Equal("Hello {{name}}", texts.GetProperty("Greeting").GetString());
        }
    }

    [Fact]
    public async Task Bootstrap_only_discloses_authorized_base_metadata_and_keeps_inline_keys_exact()
    {
        using var client = Server(o =>
        {
            Public(o);
            o.Resources["Common"] = new() { AllowAnonymous = true };
        }, EnableApplicationConfiguration).CreateClient();
        using var response = await client.GetAsync("/api/app-config?culture=ar-YE&includeLocalizationResources=true");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var section = json.RootElement.GetProperty("localization");
        Assert.Equal("rtl", section.GetProperty("currentCulture").GetProperty("direction").GetString());
        var ui = section.GetProperty("resources").GetProperty("Ui");
        Assert.Equal("Common", Assert.Single(ui.GetProperty("baseResources").EnumerateArray()).GetString());
        Assert.Equal("عنصر يمني", ui.GetProperty("texts").GetProperty("Mixed.Key_one").GetString());
    }

    [Fact]
    public async Task Bootstrap_access_and_localization_section_access_are_independent()
    {
        using var protectedClient = Server(Public, services => services.Configure<RamshaApplicationConfigurationOptions>(o =>
        {
            o.Enabled = true;
            o.Access.PolicyName = "read-localization";
        })).CreateClient();
        foreach (var (user, status) in new[] { ("", HttpStatusCode.Unauthorized), ("user", HttpStatusCode.Forbidden), ("reader", HttpStatusCode.OK) })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/app-config");
            if (user.Length > 0) request.Headers.Add("X-Test-User", user);
            using var response = await protectedClient.SendAsync(request);
            Assert.Equal(status, response.StatusCode);
        }
        using var publicClient = Server(o => { Public(o); o.ConfigAccess.PolicyName = "read-localization"; },
            EnableApplicationConfiguration).CreateClient();
        using var result = await publicClient.GetAsync("/api/app-config?includeLocalizationResources=true");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        using var json = JsonDocument.Parse(await result.Content.ReadAsStringAsync());
        Assert.False(json.RootElement.TryGetProperty("localization", out _));
    }

    [Fact]
    public async Task Batch_returns_multiple_raw_dictionaries_and_deduplicates_names()
    {
        using var client = Server(o =>
        {
            Public(o);
            o.Resources["Common"] = new() { AllowAnonymous = true };
        }).CreateClient();
        using var response = await client.GetAsync("/api/app-localization/resources?culture=en&resourceNames=Ui&resourceNames=Common&resourceNames=Ui");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("en", json.RootElement.GetProperty("culture").GetString());
        var resources = json.RootElement.GetProperty("resources");
        Assert.Equal(2, resources.EnumerateObject().Count());
        Assert.Equal("Hello {{name}}", resources.GetProperty("Ui").GetProperty("Greeting").GetString());
        Assert.Equal("base", resources.GetProperty("Common").GetProperty("Greeting").GetString());
    }

    [Theory]
    [InlineData("resourceNames=Ui&resourceNames=Backend", HttpStatusCode.Unauthorized)]
    [InlineData("resourceNames=Ui&resourceNames=Missing", HttpStatusCode.NotFound)]
    [InlineData("resourceNames=Ui&resourceNames=", HttpStatusCode.BadRequest)]
    [InlineData("resourceNames=Ui&culture=fr", HttpStatusCode.NotFound)]
    public async Task Explicit_batch_failures_do_not_return_partial_data(string query, HttpStatusCode status)
    {
        var loader = new Mock<IRamshaResourcesLoader>(MockBehavior.Strict);
        using var client = Server(o => { Public(o); o.Resources["Backend"] = new() { AllowAnonymous = false }; },
            services =>
            {
                services.AddSingleton(loader.Object);
                services.Configure<RamshaLocalizationOptions>(o => o.Resources.Get("Backend").ExposeToClient());
            }).CreateClient();
        using var response = await client.GetAsync("/api/app-localization/resources?" + query);
        Assert.Equal(status, response.StatusCode);
        Assert.DoesNotContain("Hello {{name}}", await response.Content.ReadAsStringAsync());
        loader.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Unspecified_batch_filters_denied_resources_and_limits_bound_work()
    {
        using var client = Server(o =>
        {
            Public(o);
            o.Resources["Backend"] = new() { AllowAnonymous = false };
            o.MaxResources = 1;
        }).CreateClient();
        using (var response = await client.GetAsync("/api/app-localization/resources?culture=en"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Single(json.RootElement.GetProperty("resources").EnumerateObject());
        }
        using var tooMany = await client.GetAsync("/api/app-localization/resources?culture=en&resourceNames=Ui&resourceNames=Ui");
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        using var bootstrap = Server(o =>
        {
            Public(o);
            o.Resources["Common"] = new() { AllowAnonymous = true };
            o.MaxResources = 1;
        }, EnableApplicationConfiguration).CreateClient();
        using (var metadata = await bootstrap.GetAsync("/api/app-config?culture=en"))
            Assert.Equal(HttpStatusCode.OK, metadata.StatusCode);
        using var inline = await bootstrap.GetAsync("/api/app-config?culture=en&includeLocalizationResources=true");
        Assert.Equal(HttpStatusCode.BadRequest, inline.StatusCode);
    }

    [Fact]
    public async Task Metadata_bootstrap_does_not_load_texts_and_respects_request_culture_provider_priority()
    {
        var loader = new Mock<IRamshaResourcesLoader>(MockBehavior.Strict);
        using var client = Server(Public, services =>
        {
            EnableApplicationConfiguration(services);
            services.AddSingleton(loader.Object);
        }).CreateClient();
        foreach (var (query, expected) in new[] { ("", "en"), ("?ui-culture=ar-YE", "ar-YE"), ("?culture=ar", "ar") })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/app-config" + query);
            request.Headers.AcceptLanguage.ParseAdd("en");
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(expected, json.RootElement.GetProperty("localization").GetProperty("currentCulture").GetProperty("culture").GetString());
        }
        loader.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Default_reader_batches_validate_all_names_and_take_one_provider_snapshot()
    {
        var languages = new Mock<ILocalizationLanguagesProvider>();
        languages.Setup(p => p.GetSupportedLanguagesAsync()).ReturnsAsync(new LanguageInfo[] { new("en", "English") });
        languages.Setup(p => p.GetDefaultLanguage()).ReturnsAsync(new LanguageInfo("en", "English"));
        var loader = new Mock<IRamshaResourcesLoader>();
        loader.Setup(l => l.LoadAsync(It.IsAny<ResourceDefinition>(), It.IsAny<CultureInfo>(), true))
            .ReturnsAsync(new Dictionary<string, string> { ["Key"] = "{{value}}" });
        var options = new RamshaLocalizationOptions();
        options.Resources.Add("First");
        options.Resources.Add("Second");
        var reader = new RamshaLocalizationReader(languages.Object, loader.Object, Options.Create(options));
        var before = CultureInfo.CurrentUICulture;
        var result = await reader.GetResourcesAsync(["First", "Second", "First"], "en");
        Assert.Equal(2, result!.Count);
        Assert.Equal("{{value}}", result["First"]["Key"]);
        Assert.Equal(before, CultureInfo.CurrentUICulture);
        languages.Verify(p => p.GetSupportedLanguagesAsync(), Times.Once);
        languages.Verify(p => p.GetDefaultLanguage(), Times.Once);
        loader.Verify(l => l.LoadAsync(It.IsAny<ResourceDefinition>(), It.IsAny<CultureInfo>(), true), Times.Exactly(2));
        loader.Invocations.Clear();
        Assert.Null(await reader.GetResourcesAsync(["First", "Missing"], "en"));
        loader.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Application_configuration_has_one_canonical_route()
    {
        using var client = Server(Public, EnableApplicationConfiguration).CreateClient();
        using var response = await client.GetAsync("/api/app-config?culture=en");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("en", json.RootElement.GetProperty("localization").GetProperty("currentCulture").GetProperty("culture").GetString());
    }

    [Theory]
    [InlineData("/api/application-configuration")]
    [InlineData("/api/localization/config")]
    [InlineData("/api/localization/resources")]
    [InlineData("/api/localization/resources/en/Ui")]
    public async Task Removed_routes_are_not_registered_or_redirected(string path)
    {
        using var client = Server(Public, EnableApplicationConfiguration).CreateClient();
        // Unmatched paths are subject to the host fallback policy; authenticate to observe 404.
        client.DefaultRequestHeaders.Add("X-Test-User", "user");
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public void Endpoint_options_expose_only_compact_property_names()
    {
        Assert.Equal(new[] { "Access", "Contributors", "Enabled" },
            typeof(RamshaApplicationConfigurationOptions).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray());
        Assert.Equal(new[] { "ConfigAccess", "Enabled", "MaxResources", "Resources" },
            typeof(RamshaLocalizationEndpointOptions).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray());

        var application = new RamshaApplicationConfigurationOptions();
        Assert.False(application.Enabled);
        Assert.True(application.Access.AllowAnonymous);
        var localization = new RamshaLocalizationEndpointOptions();
        Assert.False(localization.Enabled);
        Assert.True(localization.ConfigAccess.AllowAnonymous);
        Assert.Equal(64, localization.MaxResources);
        Assert.Empty(localization.Resources);
    }

    [Fact]
    public async Task Mvc_module_enables_bootstrap_and_registered_resources_without_translations()
    {
        using var client = Server(_ => { }, services =>
            new AspNetCoreMvcModule().BuildServices(new(services))).CreateClient();
        // No authentication header or endpoint-option customization: login can bootstrap.
        foreach (var path in new[] { "/api/app-config", "/api/app-localization?cultureName=en",
            "/api/app-localization/resources/en/Ui", "/api/app-localization/resources?culture=en&resourceNames=Ui&resourceNames=Common" })
        {
            using var anonymous = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, anonymous.StatusCode);
        }
        using var response = await client.GetAsync("/api/app-config?culture=en&includeLocalizationResources=true");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var resources = json.RootElement.GetProperty("localization").GetProperty("resources");
        Assert.Equal("Hello {{name}}", resources.GetProperty("Ui").GetProperty("texts").GetProperty("Greeting").GetString());
        Assert.True(resources.TryGetProperty("Common", out _));
        using var single = await client.GetAsync("/api/app-localization/resources/en/Ui");
        Assert.Equal(HttpStatusCode.OK, single.StatusCode);
        using var batch = await client.GetAsync("/api/app-localization/resources?culture=en&resourceNames=Ui&resourceNames=Common");
        Assert.Equal(HttpStatusCode.OK, batch.StatusCode);
    }

    [Fact]
    public async Task Mvc_defaults_respect_explicit_resource_map_and_host_disable()
    {
        using var client = Server(o => o.Resources["Ui"] = new() { AllowAnonymous = true }, services =>
        {
            new AspNetCoreMvcModule().BuildServices(new(services));
            services.Configure<RamshaApplicationConfigurationOptions>(o => o.Access.AllowAnonymous = true);
            services.Configure<RamshaLocalizationEndpointOptions>(o => o.ConfigAccess.AllowAnonymous = true);
        }).CreateClient();
        using var response = await client.GetAsync("/api/app-config?culture=en");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Single(json.RootElement.GetProperty("localization").GetProperty("resources").EnumerateObject());
        using var hidden = await client.GetAsync("/api/app-localization/resources/en/Common");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        using var disabled = Server(_ => { }, services =>
        {
            new AspNetCoreMvcModule().BuildServices(new(services));
            services.Configure<RamshaLocalizationEndpointOptions>(o => o.Enabled = false);
            services.Configure<RamshaApplicationConfigurationOptions>(o => o.Enabled = false);
        }).CreateClient();
        using var disabledResponse = await disabled.GetAsync("/api/app-config");
        Assert.Equal(HttpStatusCode.NotFound, disabledResponse.StatusCode);
        using var disabledResource = await disabled.GetAsync("/api/app-localization/resources/en/Ui");
        Assert.Equal(HttpStatusCode.NotFound, disabledResource.StatusCode);
    }

    [Fact]
    public async Task Application_localization_returns_own_texts_bases_and_dynamic_differences()
    {
        Write("Ui", "en", new() { ["Greeting"] = "Hello {{name}}", ["Stable"] = "same", ["JsonOnly"] = "static" });
        using var client = Server(o =>
        {
            Public(o);
            o.Resources["Common"] = new() { AllowAnonymous = true };
        }, services =>
        {
            services.AddSingleton<TestDynamicStore>();
            services.Configure<RamshaLocalizationOptions>(o => o.ResourcesStores.Add<TestDynamicStore>());
        }).CreateClient();
        foreach (var onlyDynamics in new[] { false, true })
        {
            using var response = await client.GetAsync($"/api/app-localization?cultureName=en&onlyDynamics={onlyDynamics}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl!.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var resources = json.RootElement.GetProperty("resources");
            var ui = resources.GetProperty("Ui");
            Assert.Equal("Common", Assert.Single(ui.GetProperty("baseResources").EnumerateArray()).GetString());
            var texts = ui.GetProperty("texts");
            Assert.Equal("Dynamic {{name}}", texts.GetProperty("Greeting").GetString());
            Assert.Equal("", texts.GetProperty("Empty").GetString());
            Assert.False(texts.TryGetProperty("Inherited", out _));
            Assert.Equal(!onlyDynamics, texts.TryGetProperty("Stable", out _));
            Assert.Equal(!onlyDynamics, texts.TryGetProperty("JsonOnly", out _));
            if (onlyDynamics) Assert.Empty(resources.GetProperty("Common").GetProperty("texts").EnumerateObject());
        }
    }

    [Fact]
    public async Task Application_localization_preserves_hidden_base_values_without_disclosing_names()
    {
        using var client = Server(Public).CreateClient();
        using var response = await client.GetAsync("/api/app-localization?cultureName=en");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var ui = json.RootElement.GetProperty("resources").GetProperty("Ui");
        Assert.Empty(ui.GetProperty("baseResources").EnumerateArray());
        Assert.Equal("common", ui.GetProperty("texts").GetProperty("Inherited").GetString());
    }

    [Theory]
    [InlineData("/api/app-localization", HttpStatusCode.BadRequest)]
    [InlineData("/api/app-localization?cultureName=fr", HttpStatusCode.BadRequest)]
    [InlineData("/api/app-localization?cultureName=not_a_culture!", HttpStatusCode.BadRequest)]
    public async Task Application_localization_validates_culture(string url, HttpStatusCode status)
    {
        using var client = Server(Public).CreateClient();
        using var response = await client.GetAsync(url);
        Assert.Equal(status, response.StatusCode);
    }

    [Fact]
    public async Task Application_configuration_service_runs_contributors_without_controller_changes()
    {
        using var client = Server(Public, services =>
        {
            EnableApplicationConfiguration(services);
            services.Configure<RamshaApplicationConfigurationOptions>(o => o.Contributors.Add(new TestConfigurationContributor()));
        }).CreateClient();
        using var response = await client.GetAsync("/api/app-config");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ready", json.RootElement.GetProperty("extraProperties").GetProperty("Sample.Flag").GetString());
    }

    private sealed class TestConfigurationContributor : IApplicationConfigurationContributor
    {
        public Task ContributeAsync(ApplicationConfigurationContributorContext context)
        {
            Assert.NotNull(context.Services.GetRequiredService<IRamshaLocalizationReader>());
            context.Configuration.ExtraProperties["Sample.Flag"] = "ready";
            return Task.CompletedTask;
        }
    }

    private sealed class TestDynamicStore() : LocalizationResourceStore("D")
    {
        public override bool IsDynamic => true;
        public override Task FillAsync(Dictionary<string, string> result, ResourceDefinition rootResource,
            IReadOnlyList<ResourceDefinition> hierarchy, string culture, CancellationToken cancellationToken = default)
        {
            if (culture == "en" && hierarchy.Any(r => r.Name == "Ui"))
            {
                result["Greeting"] = "Dynamic {{name}}";
                result["Stable"] = "same";
                result["Empty"] = "";
            }
            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Private_definitions_are_never_exposed_even_when_listed_in_endpoint_options(bool explicitMap)
    {
        using var server = Server(o =>
        {
            if (explicitMap)
            {
                o.Resources["Ui"] = new();
                o.Resources["Backend"] = new(); // Endpoint access cannot classify a server resource.
            }
        }, services => new AspNetCoreMvcModule().BuildServices(new(services)));
        using var client = server.CreateClient();
        foreach (var user in new[] { "", "reader" })
        {
            client.DefaultRequestHeaders.Remove("X-Test-User");
            if (user.Length > 0) client.DefaultRequestHeaders.Add("X-Test-User", user);
            foreach (var path in new[] { "/api/app-localization/resources/en/Backend", "/api/app-localization/resources?culture=en&resourceNames=Ui&resourceNames=Backend" })
            {
                using var response = await client.GetAsync(path);
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                Assert.DoesNotContain("not for the browser", await response.Content.ReadAsStringAsync());
            }
            foreach (var path in new[] { "/api/app-config?culture=en&includeLocalizationResources=true", "/api/app-localization?cultureName=en",
                "/api/app-localization?cultureName=en&onlyDynamics=true", "/api/app-localization/resources?culture=en" })
            {
                using var response = await client.GetAsync(path);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var body = await response.Content.ReadAsStringAsync();
                Assert.DoesNotContain("Backend", body);
                Assert.DoesNotContain("not for the browser", body);
                Assert.Contains("Ui", body);
            }
        }
        using var scope = server.Services.CreateScope();
        var internalRead = await scope.ServiceProvider.GetRequiredService<IRamshaLocalizationReader>().GetResourceAsync("Backend", "en");
        Assert.Equal("not for the browser", internalRead!["Secret"]); // Server reads still work.
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Public_children_cannot_export_private_ancestors_or_load_their_texts(bool transitive)
    {
        var loader = new Mock<IRamshaResourcesLoader>(MockBehavior.Strict);
        using var client = Server(Public, services =>
        {
            EnableApplicationConfiguration(services);
            services.AddSingleton(loader.Object);
            services.Configure<RamshaLocalizationOptions>(o =>
            {
                if (transitive) o.Resources.Add("Middle").ExposeToClient().Extend("Backend");
                o.Resources.Get("Ui").Extend(transitive ? "Middle" : "Backend");
            });
        }).CreateClient();
        foreach (var path in new[] { "/api/app-localization/resources/en/Ui", "/api/app-localization/resources?culture=en&resourceNames=Ui" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        foreach (var path in new[] { "/api/app-config?culture=en&includeLocalizationResources=true", "/api/app-localization?cultureName=en",
            "/api/app-localization?cultureName=en&onlyDynamics=true", "/api/app-localization/resources?culture=en" })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("Ui", body);
            Assert.DoesNotContain("Backend", body);
            Assert.DoesNotContain("Middle", body);
        }
        loader.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task A_public_child_cannot_bypass_its_client_bases_access_policy()
    {
        using var client = Server(o =>
        {
            Public(o);
            o.Resources["Common"] = new() { PolicyName = "read-localization" };
        }, EnableApplicationConfiguration).CreateClient();
        foreach (var (user, status) in new[] { ("", HttpStatusCode.Unauthorized), ("user", HttpStatusCode.Forbidden), ("reader", HttpStatusCode.OK) })
        {
            client.DefaultRequestHeaders.Remove("X-Test-User");
            if (user.Length > 0) client.DefaultRequestHeaders.Add("X-Test-User", user);
            foreach (var path in new[] { "/api/app-localization/resources/en/Ui", "/api/app-localization/resources?culture=en&resourceNames=Ui" })
            {
                using var response = await client.GetAsync(path);
                Assert.Equal(status, response.StatusCode);
            }
            foreach (var path in new[] { "/api/app-config?culture=en&includeLocalizationResources=true", "/api/app-localization?cultureName=en" })
            {
                using var response = await client.GetAsync(path);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var body = await response.Content.ReadAsStringAsync();
                if (user == "reader") Assert.Contains("Ui", body);
                else Assert.DoesNotContain("Ui", body);
            }
        }
    }

    [Fact]
    public async Task Classification_is_rechecked_even_after_endpoint_options_have_been_resolved()
    {
        using var server = Server(_ => { }, services => new AspNetCoreMvcModule().BuildServices(new(services)));
        using var client = server.CreateClient();
        using (var before = await client.GetAsync("/api/app-localization/resources/en/Ui"))
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        server.Services.GetRequiredService<IOptions<RamshaLocalizationOptions>>().Value.Resources.Get("Common").ExposeToClient(false);
        using var after = await client.GetAsync("/api/app-localization/resources/en/Ui");
        Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
    }

    private static void EnableApplicationConfiguration(IServiceCollection services)
        => services.Configure<RamshaApplicationConfigurationOptions>(o =>
        {
            o.Enabled = true;
            o.Access.AllowAnonymous = true;
        });

    private TestServer Server(Action<RamshaLocalizationEndpointOptions> configure,
        Action<IServiceCollection>? extra = null, bool localization = true)
    {
        var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddRamshaClientConfigurationServices();
            services.AddOptions<RamshaLocalizationEndpointOptions>().Configure(configure);
            services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("test", _ => { });
            services.AddAuthorization(o =>
            {
                o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
                o.AddPolicy("read-localization", p => p.RequireClaim("localization-reader", "true"));
            });
            services.AddControllers().AddApplicationPart(typeof(ApplicationLocalizationController).Assembly).AddJsonOptions(o =>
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
                    o.Resources.Add("Common").ExposeToClient();
                    o.Resources.Add("Ui").ExposeToClient().Extend("Common");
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
            app.UseRequestLocalization(new RequestLocalizationOptions
            {
                DefaultRequestCulture = new RequestCulture("ar"),
                SupportedCultures = [CultureInfo.GetCultureInfo("ar"), CultureInfo.GetCultureInfo("en"), CultureInfo.GetCultureInfo("ar-YE")],
                SupportedUICultures = [CultureInfo.GetCultureInfo("ar"), CultureInfo.GetCultureInfo("en"), CultureInfo.GetCultureInfo("ar-YE")]
            });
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
        options.ConfigAccess.AllowAnonymous = true;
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
