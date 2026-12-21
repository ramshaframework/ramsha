using Microsoft.AspNetCore.Builder;

namespace Ramsha.AspNetCore;

/// <summary>
/// Provides dynamically built <see cref="RequestLocalizationOptions"/> for each HTTP request.
/// </summary>
public interface IRamshaRequestLocalizationOptionsProvider
{
    /// <summary>Registers an optional callback customizing generated options.</summary>
    void InitializeOptions(Action<RequestLocalizationOptions>? optionsAction = null);

    /// <summary>Builds <see cref="RequestLocalizationOptions"/> reflecting current language provider state.</summary>
    Task<RequestLocalizationOptions> GetOptionsAsync();
}
