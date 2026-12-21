using Ramsha.EntityFrameworkCore.PostgreSql;

namespace Ramsha;

/// <summary>
/// Extension methods for registering PostgreSQL EF Core support on <see cref="RamshaBuilder"/>.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>
    /// Adds the <see cref="EntityFrameworkCorePostgreSqlModule"/> to the Ramsha application builder.
    /// </summary>
    /// <param name="ramsha">The Ramsha application builder.</param>
    /// <returns>The same <see cref="RamshaBuilder"/> instance for chaining.</returns>
    public static RamshaBuilder AddEFPostgreSql(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<EntityFrameworkCorePostgreSqlModule>();
        return ramsha;
    }
}
