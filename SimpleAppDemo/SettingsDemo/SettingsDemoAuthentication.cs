using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ramsha.SettingsManagement.Shared;
using Ramsha.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace SimpleAppDemo.SettingsDemo;

/// <summary>Local test identities enabled by the demo Development configuration, never registered outside Development. Not a production login mechanism.</summary>
public static class SettingsDemoAuthentication
{
    public const string Scheme = "SettingsDemo";
    public const string KeyHeader = "X-Settings-Demo-Key";
    public const string UserHeader = "X-Settings-Demo-User";

    public static IServiceCollection AddSettingsDemoAuthentication(this IServiceCollection services,
        IHostEnvironment environment, IConfiguration configuration)
    {
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("SettingsDemo:Enabled")) return services;
        if (configuration["SettingsDemo:Key"] is not { Length: >= 32 })
            throw new InvalidOperationException("SettingsDemo:Key must contain at least 32 characters. The demo Development configuration includes a public local-only sample key; never use it on a shared or public server.");
        // Development-only handler supplements real permission grants for the documented demo persona.
        // Normal users still go through the framework's permission handler.
        services.AddScoped<IAuthorizationHandler, SettingsDemoPermissionHandler>();
        services.AddAuthorization(options =>
        {
            foreach (var permission in SettingsDemoPermissionHandler.Permissions)
                options.AddPolicy(permission, policy => policy.RequireAuthenticatedUser()
                    .AddRequirements(new PermissionAuthorizationRequirement(permission)));
        });
        var fallback = new SettingsDemoFallback();
        services.AddSingleton(fallback);
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, SettingsDemoAuthenticationHandler>(Scheme, _ => { });
        // Capture the real application's schemes after normal account registration.
        // Requests without a demo header retain the existing Identity/cookie behavior.
        services.PostConfigure<AuthenticationOptions>(options =>
        {
            fallback.Authenticate = options.DefaultAuthenticateScheme ?? options.DefaultScheme;
            fallback.Challenge = options.DefaultChallengeScheme ?? options.DefaultScheme;
            fallback.Forbid = options.DefaultForbidScheme ?? fallback.Challenge;
            options.DefaultAuthenticateScheme = Scheme;
            options.DefaultChallengeScheme = Scheme;
            options.DefaultForbidScheme = Scheme;
        });
        return services;
    }
}

public sealed class SettingsDemoFallback
{
    public string? Authenticate { get; set; }
    public string? Challenge { get; set; }
    public string? Forbid { get; set; }
}

public sealed class SettingsDemoAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, IHostEnvironment environment,
    IConfiguration configuration, SettingsDemoFallback fallback)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(SettingsDemoAuthentication.KeyHeader, out var supplied))
            return fallback.Authenticate is { } normal && normal != Scheme.Name
                ? await Context.AuthenticateAsync(normal) : AuthenticateResult.NoResult();
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("SettingsDemo:Enabled"))
            return AuthenticateResult.Fail("Demo authentication is disabled.");
        if (!(Request.Path.StartsWithSegments("/api/settings") || Request.Path.StartsWithSegments("/api/demo/settings")
            || Request.Path.Equals(new PathString("/api/configuration"))))
            return AuthenticateResult.Fail("Demo credentials are restricted to settings endpoints.");
        var expected = configuration["SettingsDemo:Key"];
        if (expected is not { Length: >= 32 } || supplied.Count != 1 || supplied[0] is not { Length: <= 4096 } key
            || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(key)), SHA256.HashData(Encoding.UTF8.GetBytes(expected))))
            return AuthenticateResult.Fail("Invalid demo credentials.");
        var persona = Request.Headers[SettingsDemoAuthentication.UserHeader];
        if (persona.Count != 1 || persona[0] is not ("admin" or "alice" or "bob"))
            return AuthenticateResult.Fail("Use one of the documented demo identities.");
        var name = persona[0]!;
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "settings-demo-" + name), new(ClaimTypes.Name, name) };
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (!Request.Headers.ContainsKey(SettingsDemoAuthentication.KeyHeader) && fallback.Challenge is { } normal && normal != Scheme.Name)
            return Context.ChallengeAsync(normal, properties);
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        if (!Request.Headers.ContainsKey(SettingsDemoAuthentication.KeyHeader) && fallback.Forbid is { } normal && normal != Scheme.Name)
            return Context.ForbidAsync(normal, properties);
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}

/// <summary>Never registered outside explicitly enabled Development demo authentication.</summary>
public sealed class SettingsDemoPermissionHandler : AuthorizationHandler<PermissionAuthorizationRequirement>
{
    public static readonly string[] Permissions =
        [SettingsManagementPermissions.Default, SettingsManagementPermissions.Update, SettingsManagementPermissions.Reset];

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionAuthorizationRequirement requirement)
    {
        if (context.User.Identity is { IsAuthenticated: true, AuthenticationType: SettingsDemoAuthentication.Scheme }
            && context.User.FindFirstValue(ClaimTypes.NameIdentifier) == "settings-demo-admin"
            && Permissions.Contains(requirement.Permission, StringComparer.Ordinal))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
