using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Ramsha.Common.Domain;
using Ramsha.Security.Users;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// EF Core <see cref="SaveChangesInterceptor"/> that stamps <see cref="IEntityCreation"/>
/// audit fields on newly added entities.
/// </summary>
/// <param name="currentUser">Accessor supplying the current user's identifier.</param>
public class EntityCreationInterceptor(ICurrentUser currentUser) : SaveChangesInterceptor
{
    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context is null)
        {
            return ValueTask.FromResult(result);
        }

        var entries = context.ChangeTracker
            .Entries<IEntityCreation>()
            .Where(x => x.State == EntityState.Added)
            .ToList();

        foreach (var entry in entries)
        {
            entry.Entity.CreationDate = DateTime.UtcNow;
            entry.Entity.CreatedBy = currentUser.Id;
        }

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}
