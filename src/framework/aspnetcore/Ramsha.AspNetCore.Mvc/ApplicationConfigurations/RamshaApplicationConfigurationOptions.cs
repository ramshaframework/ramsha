namespace Ramsha.AspNetCore.Mvc;

/// <summary>Access to the application bootstrap document, separate from localization resource reads.</summary>
public class RamshaApplicationConfigurationOptions
{
    /// <summary>Enables the application configuration endpoint. Disabled by default.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Authentication and policy required to read the application configuration document.</summary>
    public RamshaLocalizationEndpointAccess EndpointAccess { get; } = new();

    /// <summary>Compatibility alias for IsEnabled.</summary>
    public bool Enabled { get => IsEnabled; set => IsEnabled = value; }

    /// <summary>Compatibility alias for EndpointAccess.</summary>
    public RamshaLocalizationEndpointAccess Access => EndpointAccess;
}
