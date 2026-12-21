using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for adding Ramsha JWT bearer authentication to an <see cref="AuthenticationBuilder"/>.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Adds JWT bearer authentication using the default scheme and options.</summary>
    public static AuthenticationBuilder AddRamshaJwt(this AuthenticationBuilder builder)
        => builder.AddRamshaJwt(JwtBearerDefaults.AuthenticationScheme, _ => { });

    /// <summary>Adds JWT bearer authentication using the default scheme and custom options.</summary>
    public static AuthenticationBuilder AddRamshaJwt(this AuthenticationBuilder builder, Action<JwtBearerOptions> configureOptions)
        => builder.AddRamshaJwt(JwtBearerDefaults.AuthenticationScheme, configureOptions);

    /// <summary>Adds JWT bearer authentication with a custom scheme name.</summary>
    public static AuthenticationBuilder AddRamshaJwt(this AuthenticationBuilder builder, string authenticationScheme, Action<JwtBearerOptions> configureOptions)
        => builder.AddRamshaJwt(authenticationScheme, "Bearer", configureOptions);

    /// <summary>Adds JWT bearer authentication with a custom scheme name and display name.</summary>
    public static AuthenticationBuilder AddRamshaJwt(this AuthenticationBuilder builder, string authenticationScheme, string displayName, Action<JwtBearerOptions> configureOptions)
    {
        return builder.AddJwtBearer(authenticationScheme, displayName, options =>
        {
            configureOptions?.Invoke(options);

            options.Events ??= new JwtBearerEvents();
            var previousOnChallenge = options.Events.OnChallenge;
            options.Events.OnChallenge = async eventContext =>
            {
                await previousOnChallenge(eventContext);
            };
        });
    }
}
