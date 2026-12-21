namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Resolves a unit-of-work-scoped <typeparamref name="TDbContext"/> instance.
/// </summary>
/// <typeparam name="TDbContext">The EF Core DbContext contract or concrete type.</typeparam>
public interface IDbContextProvider<TDbContext>
    where TDbContext : IEFDbContext
{
    /// <summary>
    /// Returns the <typeparamref name="TDbContext"/> associated with the current active unit of work.
    /// </summary>
    Task<TDbContext> GetDbContextAsync();
}
