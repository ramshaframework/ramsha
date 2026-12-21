namespace Ramsha;

/// <summary>
/// Controls which IStringLocalizer resource supplies error-code messages.
/// </summary>
public class RamshaErrorLocalizationOptions
{
    /// <summary>
    /// Resource passed to IStringLocalizerFactory.Create(Type). The Ramsha localization
    /// module defaults this to RamshaResource; select an extending application resource
    /// to override messages. With no configured resource, messages fall back to Code.
    /// </summary>
    public Type? ResourceType { get; set; }
}
