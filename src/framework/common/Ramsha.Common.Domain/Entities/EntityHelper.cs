using System.ComponentModel;
using System.Reflection;

namespace Ramsha.Common.Domain;

/// <summary>
/// Utility helpers for converting entity identifiers and discovering primary key types.
/// </summary>
public static class EntityHelper
{
    /// <summary>
    /// Converts a string representation into the strongly typed identifier <typeparamref name="TId"/>.
    /// </summary>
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

    /// <summary>
    /// Finds the primary key type parameter declared by <see cref="IEntity{TId}"/> on <paramref name="entityType"/>,
    /// or <see langword="null"/> if the entity has no single typed key.
    /// </summary>
    public static Type? FindPrimaryKeyType(Type entityType)
    {
        if (!typeof(IEntity).IsAssignableFrom(entityType))
        {
            throw new Exception(
                $"Given {nameof(entityType)} is not an entity. It should implement {typeof(IEntity).AssemblyQualifiedName}!");
        }

        foreach (var interfaceType in entityType.GetTypeInfo().GetInterfaces())
        {
            if (interfaceType.GetTypeInfo().IsGenericType &&
                interfaceType.GetGenericTypeDefinition() == typeof(IEntity<>))
            {
                return interfaceType.GenericTypeArguments[0];
            }
        }

        return null;
    }
}
