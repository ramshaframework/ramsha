namespace Ramsha.Common.Domain;

/// <summary>
/// Controls the enabled state of a specific global query filter <typeparamref name="TFilter"/>.
/// </summary>
/// <typeparam name="TFilter">The filter marker interface or entity base type.</typeparam>
public interface IGlobalQueryFilterManager<TFilter>
    where TFilter : class
{
    /// <summary>Enables the filter for the lifetime of the returned scope.</summary>
    IDisposable Enable();

    /// <summary>Disables the filter for the lifetime of the returned scope.</summary>
    IDisposable Disable();

    /// <summary>Gets a value indicating whether the filter is currently enabled.</summary>
    bool IsEnabled { get; }
}

/// <summary>
/// Controls the enabled state of global query filters by marker type.
/// </summary>
public interface IGlobalQueryFilterManager
{
    /// <summary>Enables <typeparamref name="TFilter"/> for the lifetime of the returned scope.</summary>
    IDisposable Enable<TFilter>() where TFilter : class;

    /// <summary>Disables <typeparamref name="TFilter"/> for the lifetime of the returned scope.</summary>
    IDisposable Disable<TFilter>() where TFilter : class;

    /// <summary>Returns <see langword="true"/> if <typeparamref name="TFilter"/> is currently enabled.</summary>
    bool IsEnabled<TFilter>() where TFilter : class;
}
