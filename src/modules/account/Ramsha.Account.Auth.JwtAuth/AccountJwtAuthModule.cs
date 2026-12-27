using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.AspNetCore;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;
using Ramsha.Jwt.Domain;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Authentication module configuring JWT bearer validation, refresh token generation, and generic auth controllers.
/// </summary>
public class AccountJwtAuthModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<JwtDomainModule>()
            .DependsOn<IdentityAspNetCoreModule>()
            .DependsOn<AspNetCoreMvcModule>();
    }

    /// <inheritdoc />
    public override void Prepare(PrepareContext context)
    {
        base.Prepare(context);
        context.PrepareOptions<IMvcBuilder>(builder =>
        {
            builder.AddJwtAuthGenericControllers();
        });
    }

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        var jwtValidationOptionsAction = context.Services.GetPrepareConfigureActions<RamshaJwTValidationOptions>();
        context.Services.AddOptions<RamshaJwTValidationOptions>()
            .Configure(jwtValidationOptionsAction.Configure)
            .ValidateOnStart();
        context.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<RamshaJwTValidationOptions>, RamshaJwtValidationOptionsValidator>());

        var refreshOptionsAction = context.Services.GetPrepareConfigureActions<RamshaRefreshTokenOptions>();
        context.Services.AddOptions<RamshaRefreshTokenOptions>()
            .Configure(refreshOptionsAction.Configure)
            .ValidateOnStart();
        context.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<RamshaRefreshTokenOptions>, RamshaRefreshTokenOptionsValidator>());

        var rateOptionsAction = context.Services.GetPrepareConfigureActions<JwtAuthRateLimitOptions>();
        context.Services.AddOptions<JwtAuthRateLimitOptions>().Configure(rateOptionsAction.Configure).ValidateOnStart();
        context.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<JwtAuthRateLimitOptions>, JwtAuthRateLimitOptionsValidator>());
        context.Services.TryAddSingleton<JwtAuthRateLimiter>();

        var typesOptions = context.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        context.Services.AddScoped<RefreshTokenGenerator>();
        context.Services.AddRamshaDomainManager<RefreshTokenManager>();

        context.Services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddRamshaJwt(o =>
            {
                o.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var claimsIdentity = context.Principal?.Identity as ClaimsIdentity;
                        if (claimsIdentity?.Claims.Any() != true)
                        {
                            context.Fail("This token has no claims.");
                            return;
                        }

                        var identityOptions = context.HttpContext.RequestServices.GetRequiredService<IOptions<IdentityOptions>>().Value;
                        if (claimsIdentity.FindFirst(identityOptions.ClaimsIdentity.SecurityStampClaimType) is null)
                        {
                            context.Fail("This token has no security stamp.");
                            return;
                        }

                        dynamic signInManager = context.HttpContext.RequestServices.GetRequiredService(typeof(SignInManager<>).MakeGenericType(typesOptions.GetUserTypeOrBase()));
                        var validatedUser = await signInManager.ValidateSecurityStampAsync(context.Principal);
                        if (validatedUser == null)
                        {
                            context.Fail("Token security stamp is not valid.");
                        }
                    }
                };
            });

        context.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<RamshaJwTValidationOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.RequireHttpsMetadata = jwt.RequireHttpsMetadata;
                bearer.SaveToken = jwt.SaveToken;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ClockSkew = jwt.ClockSkew,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecurityKey))
                };
            });
    }
}
