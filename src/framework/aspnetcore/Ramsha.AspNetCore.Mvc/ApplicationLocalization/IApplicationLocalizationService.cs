using System.ComponentModel.DataAnnotations;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

public sealed class ApplicationLocalizationRequest
{
    [Required] public string CultureName { get; set; } = string.Empty;
    public bool OnlyDynamics { get; set; }
}

public record RamshaApplicationLocalization(
    RamshaLocalizationLanguage CurrentCulture,
    IReadOnlyDictionary<string, RamshaClientLocalizationResource> Resources);

public interface IApplicationLocalizationService
{
    Task<RamshaResult<RamshaApplicationLocalization>> GetAsync(ApplicationLocalizationRequest input);
}
