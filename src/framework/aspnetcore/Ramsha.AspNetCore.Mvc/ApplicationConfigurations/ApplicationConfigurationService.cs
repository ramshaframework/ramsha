using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Security.Claims;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Default <see cref="IApplicationConfigurationService"/> assembling localization, client settings,
/// and contributor-supplied sections while enforcing configured access policies.
/// </summary>
public class ApplicationConfigurationService(
    IServiceProvider services,
    IPrincipalAccessor principal,
    IOptions<RamshaApplicationConfigurationOptions> options,
    IOptions<RamshaLocalizationEndpointOptions> localization) : IApplicationConfigurationService
{
    /// <inheritdoc />
    public virtual async Task<RamshaResult<RamshaApplicationConfiguration>> GetAsync(
        string? culture = null,
        bool includeLocalizationResources = false)
    {
        if (!options.Value.Enabled)
        {
            return RamshaResults.Error((RamshaResultStatus)404);
        }

        var user = principal.Principal ?? new ClaimsPrincipal();
        var status = await LocalizationEndpointSupport.CheckAccess(services, user, options.Value.Access);
        if (status != 200)
        {
            return RamshaResults.Error((RamshaResultStatus)status);
        }

        RamshaClientLocalizationConfiguration? section = null;
        if (localization.Value.Enabled)
        {
            status = await LocalizationEndpointSupport.CheckAccess(services, user, localization.Value.ConfigAccess);
            if (status is not (401 or 403))
            {
                if (status != 200)
                {
                    return RamshaResults.Error((RamshaResultStatus)status);
                }

                var result = await LocalizationEndpointSupport.ReadConfiguration(
                    services, user, localization.Value, culture, includeLocalizationResources);
                if (result.Status != 200)
                {
                    return RamshaResults.Error((RamshaResultStatus)result.Status);
                }

                section = result.Value;
            }
        }

        var configuration = new RamshaApplicationConfiguration { Localization = section };
        var clientSettings = services.GetService<Ramsha.Settings.IClientSettingsReader>();
        if (clientSettings is not null)
        {
            var values = await clientSettings.GetAsync();
            if (values.Count > 0)
            {
                configuration.ExtraProperties["settings"] = values;
            }
        }

        if (options.Value.Contributors.Count > 0)
        {
            using var scope = services.CreateScope();
            var context = new ApplicationConfigurationContributorContext(scope.ServiceProvider, configuration);
            foreach (var contributor in options.Value.Contributors)
            {
                await contributor.ContributeAsync(context);
            }
        }

        return configuration;
    }
}
