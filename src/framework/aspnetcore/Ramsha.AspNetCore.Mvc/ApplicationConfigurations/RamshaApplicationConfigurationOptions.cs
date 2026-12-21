namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Access to the application bootstrap document, separate from localization resource reads.
/// </summary>
public class RamshaApplicationConfigurationOptions
{
    /// <summary>
    /// Controls the application configuration endpoint, enabled by AspNetCoreMvcModule.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Document access, public by default for pre-login bootstrap. Protect it when adding private sections.
    /// </summary>
    public RamshaLocalizationEndpointAccess Access { get; } = new();

    /// <summary>
    /// Contributors extend the bootstrap document without changing its controller.
    /// </summary>
    public List<IApplicationConfigurationContributor> Contributors { get; } = [];
}
