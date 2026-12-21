using Microsoft.AspNetCore.Builder;

namespace Ramsha.AspNetCore;

/// <summary>
/// Options registering asynchronous configurators for <see cref="RequestLocalizationOptions"/>.
/// </summary>
public class RamshaRequestLocalizationOptions
{
    /// <summary>Gets the callbacks executed when building request localization options.</summary>
    public List<Func<IServiceProvider, RequestLocalizationOptions, Task>> RequestLocalizationOptionConfigurators { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaRequestLocalizationOptions"/>.
    /// </summary>
    public RamshaRequestLocalizationOptions()
    {
        RequestLocalizationOptionConfigurators = [];
    }
}
