namespace Ramsha;

/// <summary>
/// Executes a callback action once when disposed.
/// </summary>
public sealed class OnDispose : IDisposable
{
    private Action? _onDispose;

    /// <summary>Initializes a new instance invoking <paramref name="onDispose"/> upon disposal.</summary>
    public OnDispose(Action onDispose) => _onDispose = onDispose ?? throw new ArgumentNullException(nameof(onDispose));

    /// <inheritdoc />
    public void Dispose()
    {
        _onDispose?.Invoke();
        _onDispose = null;
    }
}

/// <summary>
/// Executes a parameterized callback action when disposed.
/// </summary>
public class OnDispose<T> : IDisposable
{
    private readonly Action<T> _action;
    private readonly T? _parameter;

    /// <summary>Initializes a new instance invoking <paramref name="action"/> with <paramref name="parameter"/> upon disposal.</summary>
    public OnDispose(Action<T> action, T parameter)
    {
        _action = action;
        _parameter = parameter;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_parameter != null)
        {
            _action(_parameter);
        }
    }
}
