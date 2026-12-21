namespace Ramsha;

/// <summary>
/// Read-only accessor for a shared object instance registered in DI.
/// </summary>
public interface IObjectAccessor<out T>
{
    /// <summary>Gets the stored object value, if initialized.</summary>
    T? Value { get; }
}

/// <summary>
/// Thread-safe mutable implementation of <see cref="IObjectAccessor{T}"/>.
/// </summary>
public class ObjectAccessor<T> : IObjectAccessor<T>
{
    private readonly object _syncLock = new();
    private T? _value;

    /// <summary>Gets or sets the stored object value in a thread-safe manner.</summary>
    public T? Value
    {
        get
        {
            lock (_syncLock)
            {
                return _value;
            }
        }
        set
        {
            lock (_syncLock)
            {
                _value = value;
            }
        }
    }

    /// <summary>Initializes an empty <see cref="ObjectAccessor{T}"/>.</summary>
    public ObjectAccessor()
    {
    }

    /// <summary>Initializes an <see cref="ObjectAccessor{T}"/> with an initial value.</summary>
    public ObjectAccessor(T? obj)
    {
        Value = obj;
    }
}
