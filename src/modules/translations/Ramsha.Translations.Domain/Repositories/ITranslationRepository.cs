using Ramsha.Common.Domain;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Repository contract for persisting <see cref="Translation"/> aggregates.
/// </summary>
public interface ITranslationRepository : IRepository<Translation, int>
{
}
