using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Persistence;

/// <summary>
/// EF Core database context persisting languages and translation overrides.
/// </summary>
[ConnectionString(TranslationsDbContextConstants.ConnectionStringName)]
public class TranslationsDbContext(DbContextOptions<TranslationsDbContext> options)
    : RamshaEFDbContext<TranslationsDbContext>(options), ITranslationsDbContext
{
    /// <inheritdoc />
    public DbSet<Translation> Translations { get; set; }

    /// <inheritdoc />
    public DbSet<Language> Languages { get; set; }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ConfigureTranslations();
    }
}
