namespace Ramsha;

/// <summary>Controls which IStringLocalizer resource supplies error-code messages.</summary>
public class RamshaErrorLocalizationOptions
{
    /// <summary>
    /// Resource passed to IStringLocalizerFactory.Create(Type). With no configured
    /// resource, an omitted message falls back to the unchanged error code.
    /// </summary>
    public Type? ResourceType { get; set; }
}
