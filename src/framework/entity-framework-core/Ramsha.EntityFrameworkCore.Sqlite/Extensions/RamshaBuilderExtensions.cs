using Ramsha.EntityFrameworkCore.Sqlite;

namespace Ramsha;

/// <summary>
/// Extension methods for registering SQLite EF Core support on <see cref="RamshaBuilder"/>.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>
    /// Adds the <see cref="EntityFrameworkCoreSqliteModule"/> to the Ramsha application builder.
    /// </summary>
    /// <param name="ramsha">The Ramsha application builder.</param>
    /// <returns>The same <see cref="RamshaBuilder"/> instance for chaining.</returns>
    public static RamshaBuilder AddEFSqliteModule(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<EntityFrameworkCoreSqliteModule>();
        return ramsha;
    }
}
