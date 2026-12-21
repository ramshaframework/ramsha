using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Persistence;

/// <summary>
/// EF Core database context contract for languages and translation overrides.
/// </summary>
[ConnectionString(TranslationsDbContextConstants.ConnectionStringName)]
public interface ITranslationsDbContext : IRamshaEFDbContext
{
    /// <summary>Gets the translation overrides set.</summary>
    DbSet<Translation> Translations { get; }

    /// <summary>Gets the supported languages set.</summary>
    DbSet<Language> Languages { get; }
}
