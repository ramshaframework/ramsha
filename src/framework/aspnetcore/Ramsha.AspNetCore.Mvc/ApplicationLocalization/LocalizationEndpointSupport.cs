using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

internal static class LocalizationEndpointSupport
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static JsonResult Json(object value) => new(value, JsonOptions);

    internal static async Task<int> CheckAccess(HttpContext context, RamshaLocalizationEndpointAccess access)
        => await CheckAccess(context.RequestServices, context.User, access);

    internal static async Task<int> CheckAccess(IServiceProvider services, ClaimsPrincipal user, RamshaLocalizationEndpointAccess access)
    {
        var authenticated = user.Identities.Any(identity => identity.IsAuthenticated);
        if (!access.AllowAnonymous && !authenticated)
        {
            return 401;
        }

        if (access.PolicyName is not null)
        {
            var authorization = services.GetService<IAuthorizationService>();
            if (authorization is null)
            {
                return 503;
            }

            var result = await authorization.AuthorizeAsync(user, resource: null, policyName: access.PolicyName);
            if (!result.Succeeded)
            {
                return authenticated ? 403 : 401;
            }
        }

        return 200;
    }

    internal static async Task<int> CheckResource(
        IServiceProvider services,
        ClaimsPrincipal user,
        RamshaLocalizationEndpointOptions options,
        string resourceName)
    {
        if (!options.Resources.ContainsKey(resourceName))
        {
            return 404;
        }

        var definitions = services.GetService<IOptions<RamshaLocalizationOptions>>()?.Value.Resources;
        if (definitions is null)
        {
            return 503;
        }

        if (!definitions.TryGetValue(resourceName, out var root) || !root.IsClient)
        {
            return 404;
        }

        IReadOnlyList<ResourceDefinition> hierarchy;
        try
        {
            hierarchy = definitions.GetHierarchy(root);
        }
        catch (InvalidOperationException)
        {
            return 503;
        }

        // A public child must never export a server-only ancestor's merged text.
        if (hierarchy.Any(resource => !resource.IsClient))
        {
            return 404;
        }

        foreach (var resource in hierarchy)
        {
            // Client-safe bases omitted from an endpoint map may still be inherited.
            // But an explicitly protected base cannot be bypassed through a child.
            if (!options.Resources.TryGetValue(resource.Name, out var access))
            {
                continue;
            }

            var status = await CheckAccess(services, user, access);
            if (status != 200)
            {
                return status;
            }
        }

        return 200;
    }

    internal static async Task<(int Status, Dictionary<string, ResourceDefinition>? Resources)> AccessibleResources(
        HttpContext context,
        RamshaLocalizationEndpointOptions options)
        => await AccessibleResources(context.RequestServices, context.User, options);

    internal static async Task<(int Status, Dictionary<string, ResourceDefinition>? Resources)> AccessibleResources(
        IServiceProvider services,
        ClaimsPrincipal user,
        RamshaLocalizationEndpointOptions options)
    {
        var definitions = services.GetService<IOptions<RamshaLocalizationOptions>>()?.Value.Resources;
        if (definitions is null)
        {
            return (503, null);
        }

        var result = new Dictionary<string, ResourceDefinition>(StringComparer.Ordinal);
        foreach (var name in options.Resources.Keys)
        {
            if (!definitions.TryGetValue(name, out var definition))
            {
                continue;
            }

            var status = await CheckResource(services, user, options, name);
            if (status is 401 or 403 or 404)
            {
                continue;
            }

            if (status != 200)
            {
                return (status, null);
            }

            result[name] = definition;
        }

        return (200, result);
    }

    internal static async Task<(int Status, RamshaClientLocalizationConfiguration? Value)> ReadConfiguration(
        HttpContext context,
        RamshaLocalizationEndpointOptions options,
        string? culture,
        bool includeTexts)
        => await ReadConfiguration(context.RequestServices, context.User, options, culture, includeTexts);

    internal static async Task<(int Status, RamshaClientLocalizationConfiguration? Value)> ReadConfiguration(
        IServiceProvider services,
        ClaimsPrincipal user,
        RamshaLocalizationEndpointOptions options,
        string? culture,
        bool includeTexts)
    {
        var reader = services.GetService<IRamshaLocalizationReader>();
        if (reader is null)
        {
            return (503, null);
        }

        var configuration = await reader.GetConfigurationAsync();
        if (configuration.DefaultCulture is null)
        {
            return (503, null);
        }

        var selected = SelectCulture(configuration, culture);
        if (selected is null)
        {
            return (404, null);
        }

        var accessible = await AccessibleResources(services, user, options);
        if (accessible.Status != 200)
        {
            return (accessible.Status, null);
        }

        var definitions = accessible.Resources!;
        Dictionary<string, Dictionary<string, string>>? texts = null;
        if (includeTexts && definitions.Count > 0)
        {
            if (options.MaxResources < 1)
            {
                return (503, null);
            }

            if (definitions.Count > options.MaxResources)
            {
                return (400, null);
            }

            texts = await reader.GetResourcesAsync(definitions.Keys.ToArray(), selected.Culture);
            if (texts is null)
            {
                return (404, null);
            }
        }

        var resources = definitions.ToDictionary(
            pair => pair.Key,
            pair => new RamshaClientLocalizationResource(
                // Do not disclose names of unexposed or unauthorized ancestors.
                pair.Value.Extends.Where(definitions.ContainsKey).ToArray())
            {
                Texts = texts is null ? null : texts[pair.Key]
            },
            StringComparer.Ordinal);

        return (200, new(configuration.DefaultCulture, configuration.Languages, selected, resources));
    }

    internal static RamshaLocalizationLanguage? SelectCulture(RamshaLocalizationConfiguration configuration, string? requested)
    {
        if (requested is not null)
        {
            var explicitCulture = Parse(requested);
            return explicitCulture is null
                ? null
                : configuration.Languages.FirstOrDefault(
                    item => string.Equals(item.Culture, explicitCulture.Name, StringComparison.OrdinalIgnoreCase));
        }

        // Request localization owns provider priority. Do not re-read headers,
        // change ambient culture, or override a cookie/query-selected culture.
        var current = CultureInfo.CurrentUICulture;
        while (current != CultureInfo.InvariantCulture)
        {
            var selected = configuration.Languages.FirstOrDefault(
                item => string.Equals(item.Culture, current.Name, StringComparison.OrdinalIgnoreCase));
            if (selected is not null)
            {
                return selected;
            }

            current = current.Parent;
        }

        return configuration.Languages.FirstOrDefault(item => item.Culture == configuration.DefaultCulture);
    }

    private static CultureInfo? Parse(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        try
        {
            var culture = CultureInfo.GetCultureInfo(name);
            return culture.Name.Length == 0 ? null : culture;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
