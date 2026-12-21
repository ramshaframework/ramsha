using Microsoft.Extensions.Localization;

namespace Ramsha.Localization.Abstractions;

/// <summary>
/// Describes a supported localization language.
/// </summary>
/// <param name="Culture">The BCP-47 culture identifier (for example, <c>en</c> or <c>ar</c>).</param>
/// <param name="DisplayName">The human-readable display name of the language.</param>
public record LanguageInfo(string Culture, string DisplayName);

/// <summary>
/// Marker abstraction extending <see cref="IStringLocalizer"/> for Ramsha localization services.
/// </summary>
public interface IRamshaStringLocalizer : IStringLocalizer
{
}
