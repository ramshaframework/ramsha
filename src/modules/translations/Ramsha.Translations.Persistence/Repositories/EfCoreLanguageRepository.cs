using Ramsha.EntityFrameworkCore;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Persistence;

/// <summary>
/// EF Core repository implementation for <see cref="Language"/> entities.
/// </summary>
public class EfCoreLanguageRepository : EFCoreRepository<ITranslationsDbContext, Language, int>, ILanguageRepository
{
}
