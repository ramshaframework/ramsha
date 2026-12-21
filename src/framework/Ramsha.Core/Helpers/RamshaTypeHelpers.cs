using System.ComponentModel;

namespace Ramsha;

/// <summary>
/// Reflection and identifier conversion helpers for discovering implementation types.
/// </summary>
public class RamshaTypeHelpers
{
    /// <summary>Finds concrete types assignable to <paramref name="baseType"/> in assemblies referencing <see cref="IRamshaModule"/>.</summary>
    public static Type[] GetRamshaTypes(Type baseType)
    {
        return GetImplementationTypes<IRamshaModule>(baseType);
    }

    /// <summary>Converts a string identifier to <typeparamref name="TId"/> using type converters or <see cref="Convert.ChangeType(object?, Type)"/>.</summary>
    public static TId? ConvertId<TId>(string stringId)
        where TId : IEquatable<TId>
    {
        var id = default(TId);

        var converter = TypeDescriptor.GetConverter(typeof(TId));
        if (converter != null && converter.CanConvertFrom(typeof(string)))
        {
            id = (TId)converter.ConvertFromInvariantString(stringId);
        }
        else
        {
            id = (TId)Convert.ChangeType(stringId, typeof(TId));
        }

        return id;
    }

    /// <summary>Finds concrete types assignable to <paramref name="baseType"/> in assemblies referencing <typeparamref name="TAssemblyMarker"/>.</summary>
    public static Type[] GetImplementationTypes<TAssemblyMarker>(Type baseType)
    {
        return RamshaAssemblyHelpers.GetAssembliesWithAccessTo(typeof(TAssemblyMarker))
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract && baseType.IsAssignableFrom(t))
            .ToArray();
    }
}
