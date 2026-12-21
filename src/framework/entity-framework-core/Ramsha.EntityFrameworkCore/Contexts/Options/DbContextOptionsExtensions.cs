using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.EntityFrameworkCore;

namespace Microsoft.EntityFrameworkCore;

/// <summary>
/// Extension methods for adding Ramsha's options extension to <see cref="DbContextOptionsBuilder"/>.
/// </summary>
public static class DbContextOptionsExtensions
{
    /// <summary>
    /// Adds or updates the context-independent <see cref="RamshaDbContextOptionsExtension"/>.
    /// </summary>
    /// <typeparam name="TDbContext">The target Ramsha EF Core DbContext type.</typeparam>
    /// <param name="optionsBuilder">The EF Core options builder.</param>
    /// <returns>The same <see cref="DbContextOptionsBuilder"/> instance for chaining.</returns>
    public static DbContextOptionsBuilder AddAbpDbContextOptionsExtension<TDbContext>(
        this DbContextOptionsBuilder optionsBuilder)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder)
            .AddOrUpdateExtension(new RamshaDbContextOptionsExtension());
        return optionsBuilder;
    }
}
