using System.Reflection;

namespace Ramsha.Common.Domain;

/// <summary>
/// Associates a logical connection string name with a DbContext or data-access type.
/// </summary>
public sealed class ConnectionStringAttribute : Attribute
{
    /// <summary>Gets the logical connection string name.</summary>
    public string Name { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="ConnectionStringAttribute"/>.
    /// </summary>
    /// <param name="name">The connection string name.</param>
    public ConnectionStringAttribute(string name)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
    }

    /// <summary>Gets the connection string name declared on <typeparamref name="T"/>, or <see langword="null"/>.</summary>
    public static string? GetNameOrNull<T>() => GetNameOrNull(typeof(T));

    /// <summary>Gets the connection string name declared on <paramref name="type"/>, or <see langword="null"/>.</summary>
    public static string? GetNameOrNull(Type type)
    {
        return type.GetTypeInfo().GetCustomAttribute<ConnectionStringAttribute>()?.Name;
    }
}
