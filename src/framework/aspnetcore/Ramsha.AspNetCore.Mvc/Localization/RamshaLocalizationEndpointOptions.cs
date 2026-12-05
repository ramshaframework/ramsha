using Ramsha.Localization.Abstractions;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>HTTP exposure of localization data. AspNetCoreMvcModule enables reads
/// and discovers public UI resources when the map is empty, without a database dependency.</summary>
public class RamshaLocalizationEndpointOptions
{
    /// <summary>Enables localization resource endpoints and the application configuration localization section.</summary>
    public bool Enabled { get; set; }

    /// <summary>Maximum resource count in a batch or inline-text bootstrap request.</summary>
    public int MaxResources { get; set; } = 64;

    /// <summary>Access to language configuration; public by default for login/bootstrap.</summary>
    public RamshaLocalizationEndpointAccess ConfigAccess { get; } = new();

    /// <summary>Case-sensitive resource allowlist and access requirements for each exposed resource.</summary>
    public Dictionary<string, RamshaLocalizationEndpointAccess> Resources { get; } = new(StringComparer.Ordinal);

    public RamshaLocalizationEndpointOptions ExposeResource<TResource>(bool allowAnonymous = true, string? policyName = null)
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
    /// <summary>Public by default for UI reads. Set false to require an authenticated identity.</summary>
    public bool AllowAnonymous { get; set; } = true;

    /// <summary>An additional authorization policy, evaluated even when AllowAnonymous is true.</summary>
    public string? PolicyName { get; set; }
}
