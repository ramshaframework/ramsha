using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Ramsha.Common.Domain;
using Ramsha.Security.Users;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// EF Core <see cref="SaveChangesInterceptor"/> that converts deletions of <see cref="ISoftDelete"/>
/// entities into updates stamping <see cref="ISoftDelete.DeletionDate"/> and <see cref="ISoftDelete.DeletedBy"/>.
/// </summary>
/// <param name="currentUser">Accessor supplying the current user's identifier.</param>
public class SoftDeleteInterceptor(ICurrentUser currentUser) : SaveChangesInterceptor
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
            .Entries<ISoftDelete>()
            .Where(x => x.State == EntityState.Deleted)
            .ToList();

        foreach (var entry in entries)
        {
            entry.Entity.DeletionDate = DateTime.UtcNow;
            entry.Entity.DeletedBy = currentUser.Id;
            entry.State = EntityState.Modified;
        }

        return ValueTask.FromResult(result);
    }
}
