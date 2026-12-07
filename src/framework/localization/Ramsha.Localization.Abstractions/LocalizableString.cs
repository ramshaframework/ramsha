using Microsoft.Extensions.Localization;

namespace Ramsha.Localization.Abstractions;

/// <summary>Stores a resource type and key, never a culture-specific translated value.</summary>
public sealed class LocalizableString : ILocalizableString
{
    public Type ResourceType { get; }
    public string Name { get; }

    private LocalizableString(Type resourceType, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ResourceType = resourceType;
        Name = name;
    }

    public static LocalizableString Create<TResource>(string name) => new(typeof(TResource), name);

    public string Localize(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        // Definitions also work in non-localized hosts; the key is the standard missing-text fallback.
        var factory = services.GetService(typeof(IStringLocalizerFactory)) as IStringLocalizerFactory;
        return factory is null ? Name : factory.Create(ResourceType)[Name].Value;
    }
}
