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

    public TranslationAuthorizationTests()
    {
        var languages = new Mock<ILanguagesService>();
        languages.Setup(s => s.Create("en", null)).ReturnsAsync(new SuccessResult<LanguageDto?>(new(1, "en", "English")));
        languages.Setup(s => s.DeleteByCulture("en")).ReturnsAsync(RamshaResults.Success());
        languages.Setup(s => s.ActivateByCulture("en")).ReturnsAsync(RamshaResults.Success());
        languages.Setup(s => s.DeactivateByCulture("en")).ReturnsAsync(RamshaResults.Success());
        languages.Setup(s => s.SetDefaultByCulture("en")).ReturnsAsync(RamshaResults.Success());
        var translations = new Mock<ITranslationsService>();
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
        var editor = new Mock<ITranslationEditorService>();
        editor.Setup(s => s.RestoreAsync("App", "en", "hello")).ReturnsAsync(RamshaResults.Success());
        editor.Setup(s => s.GetListAsync(It.IsAny<TranslationTextQuery>()))
            .ReturnsAsync(new PagedResult<TranslationTextDto>([], new(0, 10, 1)));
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
    [InlineData("DELETE", "/api/translations/entry?key=hello&resourceName=App&culture=en")]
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
    [InlineData("/api/translations/editor?resourceName=App&culture=en")]
    [InlineData("/api/translations/editor?resourceName=App&culture=en&baseCulture=ar&onlyEmpty=true")]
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
        using var response = await client.PutAsJsonAsync("/api/translations/entry", new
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
        using var response = await client.PutAsJsonAsync("/api/translations/entry", new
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
        using var response = await client.PutAsJsonAsync("/api/translations/entry", new { resourceName = "App", culture = "en", key = "hello" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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
