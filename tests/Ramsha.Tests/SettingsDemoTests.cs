using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.SettingsManagement;
using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.Persistence;
using Ramsha.UnitOfWork.Abstractions;
using SimpleAppDemo;
using SimpleAppDemo.SettingsDemo;

namespace Ramsha.Tests;

public class SettingsDemoTests
{
    private const string Key = "test-only-key-at-least-thirty-two-characters";

    [Fact]
    public async Task Demo_definitions_cover_typed_fallback_and_expose_only_safe_values()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SettingsDemo:Demo.PageSize"] = "50", ["SettingsDemo:Demo.Title"] = "Title from appsettings"
        }).Build());
        services.AddSettingsServices();
        services.AddTransient<SettingDef>();
        services.Configure<RamshaSettingsOptions>(o => { o.DefinitionProviders.Clear(); o.DefinitionProviders.Add<SettingDef>(); });
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<ISettingResolver>();
        Assert.Equal("ar", await resolver.ResolveAsync<string>(DemoSettings.Language));
        Assert.Equal(50, await resolver.ResolveAsync<int>(DemoSettings.PageSize));
        Assert.True(await resolver.ResolveAsync<bool>(DemoSettings.NotificationsEnabled));
        Assert.Equal("Title from appsettings", await resolver.ResolveAsync<string>(DemoSettings.Title));
        var definitions = await provider.GetRequiredService<ISettingDefinitionStore>().GetAllAsync();
        Assert.Equal(new[] { DemoSettings.Language, DemoSettings.NotificationsEnabled, DemoSettings.PageSize }.Order(),
            definitions.Where(d => d.IsVisibleToClients).Select(d => d.Name).Order());
        var secret = Assert.Single(definitions, d => d.Name == DemoSettings.ApiKey);
        Assert.True(secret.IsEncrypted);
        Assert.False(secret.IsVisibleToClients);
        Assert.False(secret.IsUserEditable);
        Assert.Null(secret.DefaultValue);
        Assert.Equal(new[] { "G" }, secret.Providers);
    }

    [Fact]
    public async Task Demo_uses_the_isolated_named_context_without_changing_the_framework_default()
    {
        Assert.Equal("SettingsManagement", ConnectionStringAttribute.GetNameOrNull(typeof(DemoSettingsDbContext)));
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddModule<DemoModule>());
        await using var app = builder.Build();
        Assert.Equal(typeof(DemoSettingsDbContext), app.Services.GetRequiredService<IEfDbContextTypeProvider>()
            .GetDbContextType(typeof(ISettingsManagementDbContext)));
    }

    public class DemoModule : RamshaModule
    {
        public override void Register(RegisterContext context) => context.DependsOn<SettingsManagementModule>();
        public override void BuildServices(BuildServicesContext context) => context.Services
            .AddRamshaDbContext<DemoSettingsDbContext>(options => options.ReplaceDbContext<ISettingsManagementDbContext>());
    }

    [Theory]
    [InlineData("Development", false)]
    [InlineData("Production", true)]
    public void Demo_auth_is_not_registered_unless_explicitly_enabled_in_development(string environment, bool enabled)
    {
        var services = new ServiceCollection();
        services.AddSettingsDemoAuthentication(Environment(environment), Configuration(enabled, null));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(SettingsDemoAuthenticationHandler));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(SettingsDemoFallback));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("short")]
    public void Enabled_demo_requires_a_developer_supplied_strong_key(string? key)
    {
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddSettingsDemoAuthentication(Environment("Development"), Configuration(true, key)));
    }

    [Fact]
    public async Task Demo_http_auth_limits_personas_scopes_and_preserves_normal_authentication()
    {
        using var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            var configuration = Configuration(true, Key);
            var environment = Environment("Development");
            services.AddSingleton(configuration);
            services.AddSingleton(environment);
            services.AddAuthentication("normal").AddScheme<AuthenticationSchemeOptions, NormalAuthentication>("normal", _ => { });
            services.AddRouting();
            services.AddAuthorization(SettingsAuthorizationPolicies.Configure);
            services.AddSettingsDemoAuthentication(environment, configuration);
        }).Configure(app =>
        {
            app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapGet("/api/demo/settings/effective", (HttpContext context) =>
                    context.User.FindFirstValue(ClaimTypes.NameIdentifier)!).RequireAuthorization();
                endpoints.MapGet("/api/settings/admin", () => "ok").RequireAuthorization(SettingsAuthorizationPolicies.Manage);
                endpoints.MapGet("/outside", () => "ok").RequireAuthorization();
            });
        }));
        using var client = server.CreateClient();
        async Task<HttpResponseMessage> Send(string path, string? key = null, string? persona = null, bool normal = false)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (key is not null) request.Headers.Add(SettingsDemoAuthentication.KeyHeader, key);
            if (persona is not null) request.Headers.Add(SettingsDemoAuthentication.UserHeader, persona);
            if (normal) request.Headers.Add("X-Normal-Auth", "true");
            return await client.SendAsync(request);
        }
        using (var response = await Send("/api/settings/admin", Key, "admin")) Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (var response = await Send("/api/settings/admin", Key, "alice")) Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using (var response = await Send("/api/demo/settings/effective", Key, "bob"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("settings-demo-bob", await response.Content.ReadAsStringAsync());
        }
        foreach (var (key, persona) in new[] { ("wrong", "admin"), (Key, "root"), (Key, (string?)null) })
        {
            using var response = await Send("/api/settings/admin", key, persona);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        using (var response = await Send("/outside", Key, "admin")) Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using (var response = await Send("/outside", normal: true)) Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (var response = await Send("/outside"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.True(response.Headers.Contains("X-Normal-Challenge"));
        }
        using (var response = await Send("/api/settings/admin", normal: true))
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.True(response.Headers.Contains("X-Normal-Forbid"));
        }
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", false)]
    public async Task Diagnostic_actions_do_not_read_settings_or_initialize_databases_when_disabled(string environment, bool enabled)
    {
        var resolver = new Mock<ISettingResolver>(MockBehavior.Strict);
        var work = new Mock<IUnitOfWorkManager>(MockBehavior.Strict);
        var contexts = new Mock<IDbContextProvider<ISettingsManagementDbContext>>(MockBehavior.Strict);
        var controller = new SettingsDemoController(Environment(environment), Configuration(enabled, Key), resolver.Object,
            Mock.Of<ICurrentUser>(), work.Object, contexts.Object);
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await controller.Effective());
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await controller.SecretStatus());
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await controller.InitializeDatabase());
        resolver.VerifyNoOtherCalls(); work.VerifyNoOtherCalls(); contexts.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("Host=localhost;Database=Main", "Host=localhost;Database=Main")]
    [InlineData("Host=localhost", "Host=localhost;Database=Main")]
    public async Task Initializer_refuses_missing_or_application_database_before_opening_a_context(string? settings, string? application)
    {
        var configuration = new ConfigurationBuilder().AddConfiguration(Configuration(true, Key)).AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:SettingsManagement"] = settings, ["ConnectionStrings:Default"] = application
        }).Build();
        var work = new Mock<IUnitOfWorkManager>(MockBehavior.Strict);
        var contexts = new Mock<IDbContextProvider<ISettingsManagementDbContext>>(MockBehavior.Strict);
        var controller = new SettingsDemoController(Environment("Development"), configuration,
            Mock.Of<ISettingResolver>(), Mock.Of<ICurrentUser>(), work.Object, contexts.Object);
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await controller.InitializeDatabase());
        work.VerifyNoOtherCalls(); contexts.VerifyNoOtherCalls();
    }

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(name);
        return environment.Object;
    }

    private static IConfiguration Configuration(bool enabled, string? key) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["SettingsDemo:Enabled"] = enabled.ToString(), ["SettingsDemo:Key"] = key }).Build();

    public sealed class NormalAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(Request.Headers.ContainsKey("X-Normal-Auth")
            ? AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "normal") }, Scheme.Name)), Scheme.Name))
            : AuthenticateResult.NoResult());
        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = 401; Response.Headers["X-Normal-Challenge"] = "true"; return Task.CompletedTask;
        }
        protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = 403; Response.Headers["X-Normal-Forbid"] = "true"; return Task.CompletedTask;
        }
    }
}
