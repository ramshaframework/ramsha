using Microsoft.Extensions.Localization;

namespace Ramsha.Localization.Abstractions;

/// <summary>
/// Stores a resource type and key, never a culture-specific translated value.
/// </summary>
public sealed class LocalizableString : ILocalizableString
{
    /// <summary>
    /// Gets the marker type identifying the localization resource.
    /// </summary>
    public Type ResourceType { get; }

    /// <summary>
    /// Gets the localization key within <see cref="ResourceType"/>.
    /// </summary>
    public string Name { get; }

    private LocalizableString(Type resourceType, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ResourceType = resourceType;
        Name = name;
    }

    /// <summary>
    /// Creates a new <see cref="LocalizableString"/> referencing <paramref name="name"/> in <typeparamref name="TResource"/>.
    /// </summary>
    /// <typeparam name="TResource">The localization resource marker type.</typeparam>
    /// <param name="name">The resource key name.</param>
    /// <returns>A deferred localizable string reference.</returns>
    public static LocalizableString Create<TResource>(string name) => new(typeof(TResource), name);

    /// <inheritdoc />
    public string Localize(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        // Definitions also work in non-localized hosts; the key is the standard missing-text fallback.
        var factory = services.GetService(typeof(IStringLocalizerFactory)) as IStringLocalizerFactory;
        return factory is null ? Name : factory.Create(ResourceType)[Name].Value;
    }
}
