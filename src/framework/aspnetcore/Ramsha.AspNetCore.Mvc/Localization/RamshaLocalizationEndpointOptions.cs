using Ramsha.Localization.Abstractions;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>Opt-in HTTP exposure of localization data. Resources are denied unless listed.</summary>
public class RamshaLocalizationEndpointOptions
{
    /// <summary>Enables localization resource endpoints and the application configuration localization section.</summary>
    public bool Enabled { get; set; }

    /// <summary>Compatibility alias for Enabled.</summary>
    public bool IsEnabled { get => Enabled; set => Enabled = value; }

    /// <summary>Maximum resource count in a batch or inline-text bootstrap request.</summary>
    public int MaxResources { get; set; } = 64;

    /// <summary>Compatibility alias for MaxResources.</summary>
    public int MaxResourcesPerRequest { get => MaxResources; set => MaxResources = value; }

    /// <summary>Configuration requires authentication by default, independently of resource access.</summary>
    public RamshaLocalizationEndpointAccess Config { get; } = new();

    /// <summary>Compatibility alias for Config.</summary>
    public RamshaLocalizationEndpointAccess Configuration => Config;

    /// <summary>Compatibility alias for Config.</summary>
    public RamshaLocalizationEndpointAccess ConfigurationAccess => Config;

    /// <summary>Case-sensitive resource allowlist and access requirements for each exposed resource.</summary>
    public Dictionary<string, RamshaLocalizationEndpointAccess> Resources { get; } = new(StringComparer.Ordinal);

    /// <summary>Compatibility alias for Resources.</summary>
    public Dictionary<string, RamshaLocalizationEndpointAccess> ResourceAccess => Resources;

    public RamshaLocalizationEndpointOptions ExposeResource<TResource>(bool allowAnonymous = false, string? policyName = null)
    {
        Resources[ResourceNameAttribute.GetName(typeof(TResource))] = new()
        {
            AllowAnonymous = allowAnonymous,
            PolicyName = policyName
        };
        return this;
    }
}

public class RamshaLocalizationEndpointAccess
{
    /// <summary>When false, an authenticated identity is required.</summary>
    public bool AllowAnonymous { get; set; }

    /// <summary>An additional authorization policy, evaluated even when AllowAnonymous is true.</summary>
    public string? PolicyName { get; set; }
}
