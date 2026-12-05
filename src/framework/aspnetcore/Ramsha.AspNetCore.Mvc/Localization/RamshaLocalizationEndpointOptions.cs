using Ramsha.Localization.Abstractions;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>Opt-in HTTP exposure of localization data. Resources are denied unless listed.</summary>
public class RamshaLocalizationEndpointOptions
{
    /// <summary>Enables localization resource endpoints and the application configuration localization section.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Compatibility alias for IsEnabled.</summary>
    public bool Enabled { get => IsEnabled; set => IsEnabled = value; }

    /// <summary>Maximum resource count in a batch or inline-text bootstrap request.</summary>
    public int MaxResourcesPerRequest { get; set; } = 64;

    /// <summary>Configuration requires authentication by default, independently of resource access.</summary>
    public RamshaLocalizationEndpointAccess ConfigurationAccess { get; } = new();

    /// <summary>Compatibility alias for ConfigurationAccess.</summary>
    public RamshaLocalizationEndpointAccess Configuration => ConfigurationAccess;

    /// <summary>Case-sensitive resource allowlist and access requirements for each exposed resource.</summary>
    public Dictionary<string, RamshaLocalizationEndpointAccess> ResourceAccess { get; } = new(StringComparer.Ordinal);

    /// <summary>Compatibility alias for ResourceAccess.</summary>
    public Dictionary<string, RamshaLocalizationEndpointAccess> Resources => ResourceAccess;

    public RamshaLocalizationEndpointOptions ExposeResource<TResource>(bool allowAnonymous = false, string? policyName = null)
    {
        ResourceAccess[ResourceNameAttribute.GetName(typeof(TResource))] = new()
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
