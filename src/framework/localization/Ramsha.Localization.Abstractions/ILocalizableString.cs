namespace Ramsha.Localization.Abstractions;

/// <summary>A deferred text reference resolved using the current request's localization services/culture.</summary>
public interface ILocalizableString
{
    string Localize(IServiceProvider services);
}
