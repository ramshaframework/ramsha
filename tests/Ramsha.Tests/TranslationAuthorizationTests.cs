using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Translations.Api;
using Ramsha.Translations.Contracts;

namespace Ramsha.Tests;

public sealed class TranslationAuthorizationTests : IDisposable
{
    private readonly TestServer _server;
    private readonly Mock<ITranslationsService> _translations;
    private readonly Mock<ITranslationEditorService> _editor;

    public TranslationAuthorizationTests()
    {
        var languages = new Mock<ILanguagesService>();
        languages.Setup(s => s.Create("en", null)).ReturnsAsync(new SuccessResult<LanguageDto?>(new(1, "en", "English")));
        languages.Setup(s => s.DeleteByCulture("en")).ReturnsAsync(RamshaResults.Success());
        languages.Setup(s => s.ActivateByCulture("en")).ReturnsAsync(RamshaResults.Success());
        languages.Setup(s => s.DeactivateByCulture("en")).ReturnsAsync(RamshaResults.Success());
        languages.Setup(s => s.SetDefaultByCulture("en")).ReturnsAsync(RamshaResults.Success());
        var translations = _translations = new Mock<ITranslationsService>();
        translations.Setup(s => s.SetAsync("hello", "Hello", "App", "en"))
            .ReturnsAsync(new SuccessResult<TranslationDto?>(new("hello", "Hello", "App", "en")));
        translations.Setup(s => s.SetAsync("empty", "", "App", "en"))
            .ReturnsAsync(new SuccessResult<TranslationDto?>(new("empty", "", "App", "en")));
        translations.Setup(s => s.GetAll(It.IsAny<PaginationParams>()))
            .ReturnsAsync(new PagedResult<TranslationDto>([], new(0, 10, 1)));
        translations.Setup(s => s.GetAllResources())
            .ReturnsAsync(new SuccessResult<IReadOnlyList<LocalizationResourceDto>>([]));
        languages.Setup(s => s.GetPaged(It.IsAny<PaginationParams>()))
            .ReturnsAsync(new PagedResult<LanguageDto>([], new(0, 10, 1)));
        languages.Setup(s => s.FindByCulture("en"))
            .ReturnsAsync(new SuccessResult<LanguageDto?>(new(1, "en", "English")));
        var editor = _editor = new Mock<ITranslationEditorService>();
        editor.Setup(s => s.GetAsync("App", "en", It.IsAny<PaginationParams>(), null))
            .ReturnsAsync(new PagedResult<TranslationEntryDto>([], new(0, 10, 1)));
        _server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(languages.Object).AddSingleton(translations.Object).AddSingleton(editor.Object);
            services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("test", _ => { });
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
    [InlineData("POST", "/api/languages?culture=en")]
    [InlineData("DELETE", "/api/languages/by-culture/en")]
    [InlineData("POST", "/api/languages/activate-by-culture/en")]
    [InlineData("POST", "/api/languages/deactivate-by-culture/en")]
    [InlineData("PUT", "/api/languages/default-by-culture/en")]
    [InlineData("PUT", "/api/translations?key=hello&value=Hello&resourceName=App&culture=en")]
    public async Task Every_mutation_requires_explicit_management_authorization(string method, string url)
    {
        foreach (var (user, expected) in new[] { ("", HttpStatusCode.Unauthorized), ("ordinary", HttpStatusCode.Forbidden), ("manager", HttpStatusCode.OK) })
        {
            using var client = _server.CreateClient();
            if (user.Length > 0) client.DefaultRequestHeaders.Add("X-Test-User", user);
            using var request = new HttpRequestMessage(new HttpMethod(method), url);
            using var response = await client.SendAsync(request);
            Assert.Equal(expected, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("/api/translations")]
    [InlineData("/api/translations/resources")]
    [InlineData("/api/translations?resourceName=App&culture=en")]
    [InlineData("/api/languages")]
    [InlineData("/api/languages/by-culture/en")]
    public async Task Administration_reads_require_the_same_policy(string url)
    {
        foreach (var (user, expected) in new[] { ("", HttpStatusCode.Unauthorized), ("ordinary", HttpStatusCode.Forbidden), ("manager", HttpStatusCode.OK) })
        {
            using var client = _server.CreateClient();
            if (user.Length > 0) client.DefaultRequestHeaders.Add("X-Test-User", user);
            using var response = await client.GetAsync(url);
            Assert.Equal(expected, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("", HttpStatusCode.Unauthorized)]
    [InlineData("ordinary", HttpStatusCode.Forbidden)]
    [InlineData("manager", HttpStatusCode.OK)]
    public async Task Json_body_save_uses_existing_service_and_management_policy(string user, HttpStatusCode expected)
    {
        using var client = _server.CreateClient();
        if (user.Length > 0) client.DefaultRequestHeaders.Add("X-Test-User", user);
        using var response = await client.PutAsJsonAsync("/api/translations", new
        {
            resourceName = "App", culture = "en", key = "hello", value = "Hello"
        });
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Json_save_allows_an_explicit_empty_override()
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        using var response = await client.PutAsJsonAsync("/api/translations", new
        {
            resourceName = "App", culture = "en", key = "empty", value = ""
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Json_save_rejects_missing_value()
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        using var response = await client.PutAsJsonAsync("/api/translations", new { resourceName = "App", culture = "en", key = "hello" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Existing_get_selects_database_rows_or_merged_entries_without_duplicate_routes()
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        using var rows = await client.GetAsync("/api/translations?PageSize=3&PageNumber=2");
        Assert.Equal(HttpStatusCode.OK, rows.StatusCode);
        _translations.Verify(s => s.GetAll(new PaginationParams(3, 2)), Times.Once);
        _editor.VerifyNoOtherCalls();
        _editor.Setup(s => s.GetAsync("App", "en", new PaginationParams(2, 3), "hello"))
            .ReturnsAsync(new PagedResult<TranslationEntryDto>([new("hello", "Hello", "JSON", "Hello", true)], new(5, 2, 3)));
        using var merged = await client.GetAsync("/api/translations?resourceName=App&culture=en&search=hello&PageSize=2&PageNumber=3");
        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        Assert.True(merged.Headers.CacheControl!.NoStore);
        Assert.True(merged.Headers.Contains("PagedInfo"));
        var entries = await merged.Content.ReadFromJsonAsync<List<TranslationEntryDto>>();
        Assert.Equal("JSON", Assert.Single(entries!).JsonValue);
        _editor.Verify(s => s.GetAsync("App", "en", new PaginationParams(2, 3), "hello"), Times.Once);
        _translations.Verify(s => s.GetAll(It.IsAny<PaginationParams>()), Times.Once);
    }

    [Theory]
    [InlineData("resourceName=App")]
    [InlineData("culture=en")]
    [InlineData("search=hello")]
    [InlineData("resourceName=App&culture=")]
    [InlineData("resourceName=&culture=")]
    [InlineData("search=")]
    public async Task Incomplete_merged_read_is_rejected_before_services(string query)
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        using var response = await client.GetAsync("/api/translations?" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _translations.VerifyNoOtherCalls();
        _editor.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Json_save_is_authoritative_and_does_not_merge_query_fields()
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        using var valid = await client.PutAsJsonAsync("/api/translations?key=other&value=other&resourceName=Other&culture=ar",
            new { resourceName = "App", culture = "en", key = "hello", value = "Hello" });
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        _translations.Verify(s => s.SetAsync("hello", "Hello", "App", "en"), Times.Once);
        using var missing = await client.PutAsJsonAsync("/api/translations?value=fallback",
            new { resourceName = "App", culture = "en", key = "hello" });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using var jsonNull = await client.PutAsJsonAsync<object?>("/api/translations?key=hello&value=Hello&resourceName=App&culture=en", null);
        Assert.Equal(HttpStatusCode.BadRequest, jsonNull.StatusCode);
        _translations.Verify(s => s.SetAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task Invalid_query_or_json_save_does_not_call_the_service()
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        using var query = await client.PutAsync("/api/translations?key=hello", null);
        Assert.Equal(HttpStatusCode.BadRequest, query.StatusCode);
        using var malformed = await client.PutAsync("/api/translations?key=hello&value=Hello&resourceName=App&culture=en",
            new StringContent("{", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        _translations.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("GET", "/api/translations/editor?resourceName=App&culture=en")]
    [InlineData("PUT", "/api/translations/entry")]
    public async Task Duplicate_editor_and_entry_routes_are_removed(string method, string url)
    {
        using var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "manager");
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public sealed class TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var user = Request.Headers["X-Test-User"].ToString();
            if (user.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user) };
            if (user == "manager") claims.Add(new(TranslationsAuthorizationPolicies.ManagementClaim, "true"));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name)));
        }
    }

    public void Dispose() => _server.Dispose();
}
