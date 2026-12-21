using System.Collections;
using System.Reflection;

namespace Ramsha;

/// <summary>
/// Default untyped <see cref="ITypeList"/> implementation.
/// </summary>
public class TypeList : TypeList<object>, ITypeList
{
}

/// <summary>
/// Default <see cref="ITypeList{TBaseType}"/> implementation validating element assignability at runtime.
/// </summary>
public class TypeList<TBaseType> : ITypeList<TBaseType>
{
    private readonly List<Type> _typeList;

    /// <inheritdoc />
    public int Count => _typeList.Count;

    /// <inheritdoc />
    public bool IsReadOnly => false;

    /// <inheritdoc />
    public Type this[int index]
    {
        get { return _typeList[index]; }
        set
        {
            CheckType(value);
            _typeList[index] = value;
        }
    }

    /// <summary>Initializes an empty <see cref="TypeList{TBaseType}"/>.</summary>
    public TypeList()
    {
        _typeList = new List<Type>();
    }

    /// <inheritdoc />
    public void Add<T>() where T : TBaseType
    {
        _typeList.Add(typeof(T));
    }

    /// <inheritdoc />
    public bool TryAdd<T>() where T : TBaseType
    {
        if (Contains<T>())
        {
            return false;
        }

        Add<T>();
        return true;
    }

    /// <inheritdoc />
    public void Add(Type item)
    {
        CheckType(item);
        _typeList.Add(item);
    }

    /// <inheritdoc />
    public void Insert(int index, Type item)
    {
        CheckType(item);
        _typeList.Insert(index, item);
    }

    /// <inheritdoc />
    public int IndexOf(Type item)
    {
        return _typeList.IndexOf(item);
    }

    /// <inheritdoc />
    public bool Contains<T>() where T : TBaseType
    {
        return Contains(typeof(T));
    }

    /// <inheritdoc />
    public bool Contains(Type item)
    {
        return _typeList.Contains(item);
    }

    /// <inheritdoc />
    public void Remove<T>() where T : TBaseType
    {
        _typeList.Remove(typeof(T));
    }

    /// <inheritdoc />
    public bool Remove(Type item)
    {
        return _typeList.Remove(item);
    }

    /// <inheritdoc />
    public void RemoveAt(int index)
    {
        _typeList.RemoveAt(index);
    }

    /// <inheritdoc />
    public void Clear()
    {
        _typeList.Clear();
    }

    /// <inheritdoc />
    public void CopyTo(Type[] array, int arrayIndex)
    {
        _typeList.CopyTo(array, arrayIndex);
    }

    /// <inheritdoc />
    public IEnumerator<Type> GetEnumerator()
    {
        return _typeList.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return _typeList.GetEnumerator();
    }

    private static void CheckType(Type item)
    {
        if (!typeof(TBaseType).GetTypeInfo().IsAssignableFrom(item))
        {
            throw new ArgumentException($"Given type ({item.AssemblyQualifiedName}) should be instance of {typeof(TBaseType).AssemblyQualifiedName} ", nameof(item));
        }
    }

    /// <inheritdoc />
    public void AddAfter<TExisting, TNew>()
        where TExisting : TBaseType
        where TNew : TBaseType
    {
        AddAfter(typeof(TExisting), typeof(TNew));
    }

    /// <summary>Inserts <paramref name="newType"/> immediately after <paramref name="existingType"/>.</summary>
    public void AddAfter(Type existingType, Type newType)
    {
        CheckType(newType);

        var index = _typeList.IndexOf(existingType);
        if (index < 0)
        {
            throw new ArgumentException($"Existing type {existingType.FullName} not found in the list.", nameof(existingType));
        }

        _typeList.Insert(index + 1, newType);
    }

    /// <inheritdoc />
    public void AddBefore<TExisting, TNew>()
        where TExisting : TBaseType
        where TNew : TBaseType
    {
        AddBefore(typeof(TExisting), typeof(TNew));
    }

    /// <summary>Inserts <paramref name="newType"/> immediately before <paramref name="existingType"/>.</summary>
    public void AddBefore(Type existingType, Type newType)
    {
        CheckType(newType);

        var index = _typeList.IndexOf(existingType);
        if (index < 0)
        {
            throw new ArgumentException($"Existing type {existingType.FullName} not found in the list.", nameof(existingType));
        }

        _typeList.Insert(index, newType);
    }
}
