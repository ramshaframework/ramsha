using Microsoft.Extensions.Options;

namespace Ramsha;

/// <summary>
/// Static <see cref="IOptionsSnapshot{TOptions}"/> implementation returning a fixed options instance.
/// </summary>
public class StaticOptions<TOptions> : IOptionsSnapshot<TOptions>
    where TOptions : class
{
    private readonly TOptions _options;

    /// <summary>Initializes a new instance wrapping <paramref name="options"/>.</summary>
    public StaticOptions(TOptions options)
    {
        _options = options;
    }

    /// <inheritdoc />
    public TOptions Value => _options;

    /// <inheritdoc />
    public TOptions Get(string name) => _options;
}
