using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.AspNetCore.Authentication.Jwt;
using Ramsha.Security;

namespace Ramsha.Tests;

public class AspNetCoreJwtAuthenticationTests
{
    [Fact]
    public async Task AddRamshaJwt_registers_default_bearer_scheme_and_chains_OnChallenge_handler()
    {
        var challengeCalled = false;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthentication().AddRamshaJwt(options =>
        {
            options.Authority = "https://issuer.example";
            options.Audience = "ramsha-api";
            options.Events = new JwtBearerEvents
            {
                OnChallenge = _ =>
                {
                    challengeCalled = true;
                    return Task.CompletedTask;
                }
            };
        });

        await using var provider = services.BuildServiceProvider();
        var schemes = provider.GetRequiredService<IAuthenticationSchemeProvider>();
        var scheme = await schemes.GetSchemeAsync(JwtBearerDefaults.AuthenticationScheme);
        Assert.NotNull(scheme);
        Assert.Equal("Bearer", scheme.DisplayName);

        var jwtOptions = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        Assert.Equal("https://issuer.example", jwtOptions.Authority);
        Assert.Equal("ramsha-api", jwtOptions.Audience);

        var challengeContext = new JwtBearerChallengeContext(
            new DefaultHttpContext(),
            scheme,
            jwtOptions,
            new AuthenticationProperties());
        await jwtOptions.Events.OnChallenge(challengeContext);
        Assert.True(challengeCalled);
    }

    [Fact]
    public async Task AddRamshaJwt_supports_custom_scheme_and_display_name()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthentication().AddRamshaJwt("CustomJwt", "Custom Display", options =>
        {
            options.RequireHttpsMetadata = false;
        });

        await using var provider = services.BuildServiceProvider();
        var scheme = await provider.GetRequiredService<IAuthenticationSchemeProvider>()
            .GetSchemeAsync("CustomJwt");
        Assert.NotNull(scheme);
        Assert.Equal("Custom Display", scheme.DisplayName);

        var jwtOptions = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("CustomJwt");
        Assert.False(jwtOptions.RequireHttpsMetadata);
    }

    [Fact]
    public void AspNetCoreJwtAuthenticationModule_depends_on_SecurityModule()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        var engine = services.AddRamsha(r => r.AddModule<AspNetCoreJwtAuthenticationModule>());

        Assert.Contains(engine.Modules, m => m.Type == typeof(SecurityModule));
        Assert.Contains(engine.Modules, m => m.Type == typeof(AspNetCoreJwtAuthenticationModule));
    }
}
