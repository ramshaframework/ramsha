using System.Net;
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
        _server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(languages.Object).AddSingleton(translations.Object);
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
