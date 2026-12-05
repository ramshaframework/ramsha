namespace Ramsha.AspNetCore.Mvc;

/// <summary>Access to the application bootstrap document, separate from localization resource reads.</summary>
public class RamshaApplicationConfigurationOptions
{
    /// <summary>Enables the application configuration endpoint. Disabled by default.</summary>
    public bool Enabled { get; set; }

    /// <summary>Authentication and policy required to read the application configuration document.</summary>
    public RamshaLocalizationEndpointAccess Access { get; } = new();

    /// <summary>Compatibility alias for Enabled.</summary>
    public bool IsEnabled { get => Enabled; set => Enabled = value; }

    /// <summary>Compatibility alias for Access.</summary>
    public RamshaLocalizationEndpointAccess EndpointAccess => Access;
}
