using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Localization;
using Ramsha.Security.Claims;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Client localization bundles, independent of the database-management module.
/// </summary>
public class ApplicationLocalizationService(
    IServiceProvider services,
    IPrincipalAccessor principal,
    IOptions<RamshaLocalizationEndpointOptions> options) : IApplicationLocalizationService
{
    /// <inheritdoc />
    public virtual async Task<RamshaResult<RamshaApplicationLocalization>> GetAsync(ApplicationLocalizationRequest input)
    {
        if (!options.Value.Enabled)
        {
            return RamshaResults.Error((RamshaResultStatus)404);
        }

        var user = principal.Principal ?? new ClaimsPrincipal();
        var status = await LocalizationEndpointSupport.CheckAccess(services, user, options.Value.ConfigAccess);
        if (status != 200)
        {
            return RamshaResults.Error((RamshaResultStatus)status);
        }

        var reader = services.GetService<IRamshaLocalizationReader>();
        var loader = services.GetService<IRamshaResourcesLoader>();
        if (reader is null || loader is null)
        {
            return RamshaResults.Error((RamshaResultStatus)503);
        }

        var configuration = await reader.GetConfigurationAsync();
        if (configuration.DefaultCulture is null)
        {
            return RamshaResults.Error((RamshaResultStatus)503);
        }

        if (string.IsNullOrWhiteSpace(input.CultureName))
        {
            return RamshaResults.Error((RamshaResultStatus)400);
        }

        var culture = LocalizationEndpointSupport.SelectCulture(configuration, input.CultureName);
        if (culture is null)
        {
            return RamshaResults.Error((RamshaResultStatus)400);
        }

        var accessible = await LocalizationEndpointSupport.AccessibleResources(services, user, options.Value);
        if (accessible.Status != 200)
        {
            return RamshaResults.Error((RamshaResultStatus)accessible.Status);
        }

        var definitions = accessible.Resources!;
        if (options.Value.MaxResources < 1)
        {
            return RamshaResults.Error((RamshaResultStatus)503);
        }

        if (definitions.Count > options.Value.MaxResources)
        {
            return RamshaResults.Error((RamshaResultStatus)400);
        }

        var all = services.GetRequiredService<IOptions<RamshaLocalizationOptions>>().Value.Resources;
        var resources = new Dictionary<string, RamshaClientLocalizationResource>(StringComparer.Ordinal);
        var selected = CultureInfo.GetCultureInfo(culture.Culture);
        foreach (var (name, definition) in definitions)
        {
            // Normal bundles contain each resource's own texts; the client follows
            // baseResources. Access checks already rejected server-only or denied
            // ancestors. Flatten only client-safe bases omitted from the endpoint map,
            // without publishing their names as independently available resources.
            var flatten = all.GetHierarchy(definition).Any(r => !definitions.ContainsKey(r.Name));
            var read = new LocalizationResourceReadOptions(IncludeBases: flatten);
            var texts = await loader.LoadAsync(definition, selected, read);
            if (input.OnlyDynamics)
            {
                var baseline = await loader.LoadAsync(definition, selected, read with { IncludeDynamics = false });
                texts = texts.Where(pair => !baseline.TryGetValue(pair.Key, out var value) || pair.Value != value)
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            }

            resources[name] = new(definition.Extends.Where(definitions.ContainsKey).ToArray()) { Texts = texts };
        }

        return new RamshaApplicationLocalization(culture, resources);
    }
}
