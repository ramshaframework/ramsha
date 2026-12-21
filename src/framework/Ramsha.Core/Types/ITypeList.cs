namespace Ramsha;

/// <summary>
/// List of arbitrary <see cref="Type"/> entries.
/// </summary>
public interface ITypeList : ITypeList<object>
{
}

/// <summary>
/// List of <see cref="Type"/> entries constrained to types assignable to <typeparamref name="TBaseType"/>.
/// </summary>
public interface ITypeList<in TBaseType> : IList<Type>
{
    /// <summary>Adds <typeparamref name="T"/> to the list.</summary>
    void Add<T>() where T : TBaseType;

    /// <summary>Adds <typeparamref name="T"/> if it is not already present, returning <see langword="true"/> if added.</summary>
    bool TryAdd<T>() where T : TBaseType;

    /// <summary>Returns <see langword="true"/> if <typeparamref name="T"/> is present in the list.</summary>
    bool Contains<T>() where T : TBaseType;

    /// <summary>Removes <typeparamref name="T"/> from the list.</summary>
    void Remove<T>() where T : TBaseType;

    /// <summary>Inserts <typeparamref name="TNew"/> immediately after <typeparamref name="TExisting"/>.</summary>
    void AddAfter<TExisting, TNew>()
        where TExisting : TBaseType
        where TNew : TBaseType;

    /// <summary>Inserts <typeparamref name="TNew"/> immediately before <typeparamref name="TExisting"/>.</summary>
    public void AddBefore<TExisting, TNew>()
        where TExisting : TBaseType
        where TNew : TBaseType;
}
