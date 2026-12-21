namespace Ramsha;

/// <summary>
/// Singleton no-op <see cref="IDisposable"/> implementation.
/// </summary>
public class NullDisposable : IDisposable
{
    /// <summary>Gets the shared <see cref="NullDisposable"/> instance.</summary>
    public static NullDisposable Instance { get; } = new();

    private NullDisposable()
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
