using Ramsha.Localization.Abstractions;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>HTTP exposure of localization data. Plain MVC hosts opt in explicitly;
/// TranslationsModule enables reads and discovers authenticated resources when the map is empty.</summary>
public class RamshaLocalizationEndpointOptions
{
    /// <summary>Enables localization resource endpoints and the application configuration localization section.</summary>
    public bool Enabled { get; set; }

    /// <summary>Maximum resource count in a batch or inline-text bootstrap request.</summary>
    public int MaxResources { get; set; } = 64;

    /// <summary>Configuration requires authentication by default, independently of resource access.</summary>
    public RamshaLocalizationEndpointAccess ConfigAccess { get; } = new();

    /// <summary>Case-sensitive resource allowlist and access requirements for each exposed resource.</summary>
    public Dictionary<string, RamshaLocalizationEndpointAccess> Resources { get; } = new(StringComparer.Ordinal);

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
