using Ramsha.EntityFrameworkCore.SqlServer;

namespace Ramsha;

/// <summary>
/// Extension methods for registering SQL Server EF Core support on <see cref="RamshaBuilder"/>.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>
    /// Adds the <see cref="EntityFrameworkCoreSqlServerModule"/> to the Ramsha application builder.
    /// </summary>
    /// <param name="ramsha">The Ramsha application builder.</param>
    /// <returns>The same <see cref="RamshaBuilder"/> instance for chaining.</returns>
    public static RamshaBuilder AddEFSqlServer(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<EntityFrameworkCoreSqlServerModule>();
        return ramsha;
    }
}
