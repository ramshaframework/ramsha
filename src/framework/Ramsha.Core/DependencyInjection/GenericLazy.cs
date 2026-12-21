using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// <see cref="Lazy{T}"/> specialization that supports DI-backed construction and implicit unwrapping to <typeparamref name="T"/>.
/// </summary>
public class GenericLazy<T> : Lazy<T>
{
    /// <inheritdoc />
    public GenericLazy() { }

    /// <inheritdoc />
    public GenericLazy(bool isThreadSafe) : base(isThreadSafe) { }

    /// <inheritdoc />
    public GenericLazy(Func<T> valueFactory) : base(valueFactory) { }

    /// <inheritdoc />
    public GenericLazy(LazyThreadSafetyMode mode) : base(mode) { }

    /// <inheritdoc />
    public GenericLazy(T value) : base(value) { }

    /// <inheritdoc />
    public GenericLazy(Func<T> valueFactory, bool isThreadSafe) : base(valueFactory, isThreadSafe) { }

    /// <inheritdoc />
    public GenericLazy(Func<T> valueFactory, LazyThreadSafetyMode mode) : base(valueFactory, mode) { }

    /// <summary>Initializes a new instance that resolves <typeparamref name="T"/> from <paramref name="serviceProvider"/> on first access.</summary>
    public GenericLazy(IServiceProvider serviceProvider) : this(() => serviceProvider.GetRequiredService<T>()) { }

    /// <summary>Implicitly evaluates and returns <see cref="Lazy{T}.Value"/>.</summary>
    public static implicit operator T(GenericLazy<T> value) => value.Value;
}
