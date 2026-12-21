namespace Ramsha.Localization.Abstractions;

/// <summary>
/// A deferred text reference resolved using the current request's localization services and culture.
/// </summary>
public interface ILocalizableString
{
    /// <summary>
    /// Resolves the localized text using services from <paramref name="services"/>.
    /// </summary>
    /// <param name="services">The service provider supplying localization services.</param>
    /// <returns>The localized string, or a fallback key when no translation is available.</returns>
    string Localize(IServiceProvider services);
}
