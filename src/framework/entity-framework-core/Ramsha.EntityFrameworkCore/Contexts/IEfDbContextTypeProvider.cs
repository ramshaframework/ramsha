using Microsoft.Extensions.Options;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Resolves the effective EF Core DbContext type after applying any configured replacements.
/// </summary>
public interface IEfDbContextTypeProvider
{
    /// <summary>
    /// Returns the replacement DbContext type registered for <paramref name="dbContextType"/>,
    /// or <paramref name="dbContextType"/> itself if not replaced.
    /// </summary>
    /// <param name="dbContextType">The requested DbContext type or interface.</param>
    Type GetDbContextType(Type dbContextType);
}

/// <summary>
/// Default <see cref="IEfDbContextTypeProvider"/> reading replacements from <see cref="RamshaDbContextOptions"/>.
/// </summary>
public class EfDbContextTypeProvider : IEfDbContextTypeProvider
{
    private readonly RamshaDbContextOptions _options;

    /// <summary>
    /// Initializes a new instance of <see cref="EfDbContextTypeProvider"/>.
    /// </summary>
    /// <param name="options">Configured DbContext options.</param>
    public EfDbContextTypeProvider(IOptions<RamshaDbContextOptions> options)
    {
        _options = options.Value;
    }

    /// <inheritdoc />
    public virtual Type GetDbContextType(Type dbContextType)
    {
        return _options.GetReplacedTypeOrSelf(dbContextType);
    }
}
