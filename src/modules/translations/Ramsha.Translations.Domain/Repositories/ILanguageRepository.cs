using Ramsha.Common.Domain;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Repository contract for persisting <see cref="Language"/> aggregates.
/// </summary>
public interface ILanguageRepository : IRepository<Language, int>
{
}
