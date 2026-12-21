using System.ComponentModel.DataAnnotations;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Query parameters for loading a client localization bundle.
/// </summary>
public sealed class ApplicationLocalizationRequest
{
    /// <summary>Gets or sets the target culture name.</summary>
    [Required]
    public string CultureName { get; set; } = string.Empty;

    /// <summary>Gets or sets whether to return only dynamic overrides differing from static defaults.</summary>
    public bool OnlyDynamics { get; set; }
}

/// <summary>
/// Client localization bundle payload containing the resolved culture and accessible resources.
/// </summary>
public record RamshaApplicationLocalization(
    RamshaLocalizationLanguage CurrentCulture,
    IReadOnlyDictionary<string, RamshaClientLocalizationResource> Resources);

/// <summary>
/// Loads client-accessible localization bundles while enforcing resource access policies.
/// </summary>
public interface IApplicationLocalizationService
{
    /// <summary>Retrieves the localization bundle described by <paramref name="input"/>.</summary>
    Task<RamshaResult<RamshaApplicationLocalization>> GetAsync(ApplicationLocalizationRequest input);
}
