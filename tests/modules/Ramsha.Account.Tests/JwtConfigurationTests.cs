using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Ramsha.Account.Auth.JwtAuth;

namespace Ramsha.Tests;

public sealed class JwtConfigurationTests
{
    private const string Key = "ramsha-jwt-configuration-test-key-not-for-production-1234567890";

    [Fact]
    public void Defaults_are_safe_and_a_signing_key_is_required()
    {
        var options = new RamshaJwTValidationOptions();
        Assert.Equal("RAMSHA_IDENTITY", options.Issuer);
        Assert.Equal("RAMSHA_IDENTITY", options.Audience);
        Assert.Equal(TimeSpan.FromHours(1), options.AccessTokenExpiration);
        Assert.True(options.RequireHttpsMetadata);
        Assert.False(options.SaveToken);
        Assert.Equal(TimeSpan.Zero, options.ClockSkew);
        Assert.Throws<ArgumentException>(options.Validate);

        options.SecurityKey = Key;
        options.Validate();
    }

    [Fact]
    public void Invalid_signing_key_issuer_audience_lifetime_and_skew_are_rejected()
    {
        var options = new RamshaJwTValidationOptions { SecurityKey = new string('x', 31) };
        Assert.Contains("32", Assert.Throws<ArgumentException>(options.Validate).Message);
        options.SecurityKey = Key;
        options.Issuer = " ";
        Assert.Contains("issuer", Assert.Throws<ArgumentException>(options.Validate).Message, StringComparison.OrdinalIgnoreCase);
        options.Issuer = "issuer";
        options.Audience = " ";
        Assert.Contains("audience", Assert.Throws<ArgumentException>(options.Validate).Message, StringComparison.OrdinalIgnoreCase);
        options.Audience = "audience";
        options.AccessTokenExpiration = TimeSpan.Zero;
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
        options.AccessTokenExpiration = TimeSpan.FromMinutes(1);
        options.ClockSkew = TimeSpan.FromSeconds(-1);
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
        options.ClockSkew = TimeSpan.FromSeconds(1);
        options.Validate();
    }

    [Fact]
    public void Bearer_validation_uses_the_same_effective_options_as_the_controller()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddRamsha(builder => builder.AddAccountJwtAuth(options =>
        {
            options.SecurityKey = Key;
            options.Issuer = "issuer";
            options.Audience = "initial-audience";
            options.AccessTokenExpiration = TimeSpan.FromMinutes(15);
            options.RequireHttpsMetadata = false;
            options.SaveToken = true;
            options.ClockSkew = TimeSpan.FromSeconds(5);
        }));
        services.Configure<RamshaJwTValidationOptions>(options => options.Audience = "late-audience");
        using var provider = services.BuildServiceProvider();

        var jwt = provider.GetRequiredService<IOptions<RamshaJwTValidationOptions>>().Value;
        var bearer = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        Assert.Equal("issuer", jwt.Issuer);
        Assert.Equal("late-audience", jwt.Audience);
        Assert.Equal(jwt.Issuer, bearer.TokenValidationParameters.ValidIssuer);
        Assert.Equal(jwt.Audience, bearer.TokenValidationParameters.ValidAudience);
        Assert.True(bearer.TokenValidationParameters.ValidateIssuerSigningKey);
        Assert.True(bearer.TokenValidationParameters.ValidateIssuer);
        Assert.True(bearer.TokenValidationParameters.ValidateAudience);
        Assert.True(bearer.TokenValidationParameters.ValidateLifetime);
        Assert.Equal(jwt.ClockSkew, bearer.TokenValidationParameters.ClockSkew);
        Assert.Equal(Encoding.UTF8.GetBytes(Key), Assert.IsType<SymmetricSecurityKey>(bearer.TokenValidationParameters.IssuerSigningKey).Key);
        Assert.Contains(SecurityAlgorithms.HmacSha256, bearer.TokenValidationParameters.ValidAlgorithms!);
        Assert.False(bearer.RequireHttpsMetadata);
        Assert.True(bearer.SaveToken);
    }

    [Fact]
    public void Refresh_options_reject_invalid_lifetime_and_cookie_configuration()
    {
        var options = new RamshaRefreshTokenOptions();
        Assert.False(options.ReturnRefreshTokenInResponse);
        options.Validate();
        options.Expiration = TimeSpan.Zero;
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
        options.Expiration = TimeSpan.FromDays(1);
        options.CookieOptions = null!;
        Assert.Throws<ArgumentNullException>(options.Validate);
        options.CookieOptions = new() { SameSite = (Microsoft.AspNetCore.Http.SameSiteMode)42 };
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddRamsha(builder => builder.AddAccountJwtAuth(jwt => jwt.SecurityKey = Key)
            .PrepareOptions<RamshaRefreshTokenOptions>(refresh => refresh.Expiration = TimeSpan.Zero));
        using var provider = services.BuildServiceProvider();
        Assert.Contains("positive", Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<RamshaRefreshTokenOptions>>().Value).Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rate_limit_options_are_registered_and_invalid_configuration_is_rejected()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddRamsha(builder => builder.AddAccountJwtAuth(jwt => jwt.SecurityKey = Key)
            .PrepareOptions<JwtAuthRateLimitOptions>(options => options.LoginPermitLimit = 3));
        using var provider = services.BuildServiceProvider();
        Assert.Equal(3, provider.GetRequiredService<IOptions<JwtAuthRateLimitOptions>>().Value.LoginPermitLimit);
        Assert.NotNull(provider.GetRequiredService<JwtAuthRateLimiter>());

        var invalid = new ServiceCollection();
        invalid.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        invalid.AddRamsha(builder => builder.AddAccountJwtAuth(jwt => jwt.SecurityKey = Key)
            .PrepareOptions<JwtAuthRateLimitOptions>(options => options.RefreshPermitLimit = 0));
        using var invalidProvider = invalid.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => invalidProvider.GetRequiredService<IOptions<JwtAuthRateLimitOptions>>().Value);
    }

    [Fact]
    public void Missing_key_fails_when_options_are_resolved()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddRamsha(builder => builder.AddAccountJwtAuth());
        using var provider = services.BuildServiceProvider();

        var error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<RamshaJwTValidationOptions>>().Value);
        Assert.Contains("32", error.Message);
    }
}
