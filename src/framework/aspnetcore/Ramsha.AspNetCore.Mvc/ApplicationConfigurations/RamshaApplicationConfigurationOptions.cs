namespace Ramsha.AspNetCore.Mvc;

/// <summary>Access to the application bootstrap document, separate from localization resource reads.</summary>
public class RamshaApplicationConfigurationOptions
{
    public bool Enabled { get; set; }
    public RamshaLocalizationEndpointAccess Access { get; } = new();
}
