namespace Ramsha;

/// <summary>
/// Maps base types or typed keys to replacement implementation types.
/// </summary>
public sealed class RamshaTypeReplacementOptions
{
    private readonly Dictionary<Type, Type> _replacements = new();

    /// <summary>Gets the registered type replacement mappings.</summary>
    public IReadOnlyDictionary<Type, Type> Replacements => _replacements;

    /// <summary>Maps <typeparamref name="TBase"/> to <typeparamref name="TImplementation"/>.</summary>
    public RamshaTypeReplacementOptions ReplaceBase<TBase, TImplementation>()
        where TImplementation : TBase
    {
        ReplaceBase(typeof(TBase), typeof(TImplementation));
        return this;
    }

    /// <summary>Maps typed key <typeparamref name="TKey"/> to <typeparamref name="TTarget"/>.</summary>
    public RamshaTypeReplacementOptions Replace<TKey, TTarget>()
        where TKey : IRamshaTypedKey
    {
        Replace(typeof(TKey), typeof(TTarget));
        return this;
    }

    /// <summary>Maps a typed key <paramref name="key"/> to <paramref name="targetType"/>.</summary>
    public RamshaTypeReplacementOptions Replace(Type key, Type targetType)
    {
        if (!typeof(IRamshaTypedKey).IsAssignableFrom(key))
        {
            throw new ArgumentException($"The Type {key.FullName} is not a typed key.");
        }

        _replacements[key] = targetType;
        return this;
    }

    /// <summary>Maps <paramref name="baseType"/> to an assignable <paramref name="implementationType"/>.</summary>
    public RamshaTypeReplacementOptions ReplaceBase(Type baseType, Type implementationType)
    {
        if (!baseType.IsAssignableFrom(implementationType))
        {
            throw new ArgumentException($"{implementationType.FullName} must inherit from {baseType.FullName}");
        }

        _replacements[baseType] = implementationType;
        return this;
    }

    /// <summary>Returns the replacement for <paramref name="keyType"/>, or <paramref name="keyType"/> itself if unmapped.</summary>
    public Type GetOrSelf(Type keyType)
    {
        return _replacements.TryGetValue(keyType, out var impl)
            ? impl
            : keyType;
    }

    /// <summary>Returns the replacement for <paramref name="keyType"/>, or <see langword="null"/> if unmapped.</summary>
    public Type? GetOrNull(Type keyType)
    {
        return _replacements.TryGetValue(keyType, out var impl)
            ? impl
            : null;
    }

    /// <summary>Attempts to look up the replacement mapped for <paramref name="keyType"/>.</summary>
    public bool TryGet(Type keyType, out Type targetType)
        => _replacements.TryGetValue(keyType, out targetType);

    /// <summary>Returns the replacement for <typeparamref name="T"/>, or <see langword="null"/> if unmapped.</summary>
    public Type? GetOrNull<T>()
    {
        return GetOrNull(typeof(T));
    }

    /// <summary>Returns the replacement for <typeparamref name="TBase"/>, or <typeparamref name="TBase"/> itself if unmapped.</summary>
    public Type GetOrSelf<TBase>()
        => GetOrSelf(typeof(TBase));
}
