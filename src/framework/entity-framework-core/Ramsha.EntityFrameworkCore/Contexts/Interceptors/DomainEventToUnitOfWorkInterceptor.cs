using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// EF Core <see cref="SaveChangesInterceptor"/> that transfers domain events from tracked
/// <see cref="IHasDomainEvent"/> entities onto the active unit of work after save succeeds.
/// </summary>
/// <param name="unitOfWorkManager">Manager providing the current active unit of work.</param>
public class DomainEventToUnitOfWorkInterceptor(IUnitOfWorkManager unitOfWorkManager) : SaveChangesInterceptor
{
    /// <inheritdoc />
    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context is not null)
        {
            EnqueueEvents(context);
        }

        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    private static IEnumerable<IHasDomainEvent> GetEntitiesHasDomainEvents(DbContext context)
    {
        return context.ChangeTracker
            .Entries<IHasDomainEvent>()
            .Select(e => e.Entity)
            .Where(x => x.GetEvents().Any())
            .ToArray();
    }

    private void EnqueueEvents(DbContext? context)
    {
        if (context == null)
        {
            return;
        }

        var entities = GetEntitiesHasDomainEvents(context);
        if (!entities.Any())
        {
            return;
        }

        var uow = unitOfWorkManager.Current;
        if (uow is null)
        {
            return;
        }

        foreach (var entity in entities)
        {
            foreach (var e in entity.GetEvents())
            {
                uow.EnqueueLocalEvent(new UoWLocalEvent(e.Data));
            }

            entity.ClearEvents();
        }
    }
}
