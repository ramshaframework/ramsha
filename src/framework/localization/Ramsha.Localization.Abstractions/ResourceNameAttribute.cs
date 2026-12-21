namespace Ramsha.Localization.Abstractions;

/// <summary>
/// Assigns an explicit logical name to a localization resource marker type.
/// </summary>
public class ResourceNameAttribute : Attribute
{
    /// <summary>
    /// Gets the logical resource name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="ResourceNameAttribute"/>.
    /// </summary>
    /// <param name="name">The logical name of the localization resource.</param>
    public ResourceNameAttribute(string name)
    {
        Name = name;
    }

    /// <summary>
    /// Finds the <see cref="ResourceNameAttribute"/> applied to <paramref name="resourceType"/>, if present.
    /// </summary>
    /// <param name="resourceType">The resource marker type to inspect.</param>
    /// <returns>The attribute instance, or <see langword="null"/> if not found.</returns>
    public static ResourceNameAttribute? FindAttribute(Type resourceType)
    {
        return resourceType
            .GetCustomAttributes(true)
            .OfType<ResourceNameAttribute>()
            .FirstOrDefault();
    }

    /// <summary>
    /// Returns the explicit resource name from <see cref="ResourceNameAttribute"/>,
    /// falling back to <see cref="Type.FullName"/>.
    /// </summary>
    /// <param name="resourceType">The resource marker type.</param>
    /// <returns>The resolved resource name.</returns>
    public static string GetName(Type resourceType)
    {
        return (FindAttribute(resourceType)?.Name ?? resourceType.FullName)!;
    }
}
