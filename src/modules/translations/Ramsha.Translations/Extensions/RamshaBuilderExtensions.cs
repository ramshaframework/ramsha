using Ramsha.Translations;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling the translations module.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>Registers <see cref="TranslationsModule"/>.</summary>
    public static RamshaBuilder AddTranslations(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<TranslationsModule>();
        return ramsha;
    }
}
