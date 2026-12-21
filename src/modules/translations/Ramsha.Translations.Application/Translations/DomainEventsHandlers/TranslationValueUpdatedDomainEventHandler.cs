using Ramsha.Caching;
using Ramsha.Localization;
using Ramsha.LocalMessaging.Abstractions;
using Ramsha.Translations.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Translations.Application;

/// <summary>
/// Invalidates cached localization resources after a translation value changes.
/// </summary>
public class TranslationValueUpdatedDomainEventHandler(IRamshaCache cache, IUnitOfWorkManager unitOfWorkManager)
    : ILocalEventHandler<TranslationValueUpdatedDomainEvent>
{
    /// <inheritdoc />
    public async Task HandleAsync(TranslationValueUpdatedDomainEvent message, CancellationToken cancellationToken = default)
    {
        var resourceName = message.Translation.ResourceName;

        var tag = RamshaResourcesLoader.ResourceTagPrefix + resourceName;
        var uow = unitOfWorkManager.Current;
        if (uow is null)
        {
            await cache.RemoveByTagAsync(tag, cancellationToken);
            return;
        }

        var key = $"Translations.CacheInvalidation:{tag}";
        if (uow.Items.TryAdd(key, true))
        {
            // Do not capture request cancellation: a committed write must
            // invalidate the cache even if the client has disconnected.
            uow.OnCompleted(async () => await cache.RemoveByTagAsync(tag, CancellationToken.None));
        }
    }
}
