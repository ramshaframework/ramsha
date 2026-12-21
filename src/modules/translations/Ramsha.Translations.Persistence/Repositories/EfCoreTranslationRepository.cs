using Ramsha.EntityFrameworkCore;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Persistence;

/// <summary>
/// EF Core repository implementation for <see cref="Translation"/> entities.
/// </summary>
public class EfCoreTranslationRepository : EFCoreRepository<ITranslationsDbContext, Translation, int>, ITranslationRepository
{
}
