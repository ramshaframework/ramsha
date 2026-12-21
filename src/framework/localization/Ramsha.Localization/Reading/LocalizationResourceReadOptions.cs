namespace Ramsha.Localization;

/// <summary>
/// Independent controls for culture fallback, resource inheritance, and runtime overrides.
/// </summary>
/// <param name="IncludeParents">Whether to fall back to parent cultures (for example, <c>en</c> for <c>en-US</c>).</param>
/// <param name="IncludeBases">Whether to include entries from extended base resources.</param>
/// <param name="IncludeDynamics">Whether to include entries from dynamic runtime override stores.</param>
public sealed record LocalizationResourceReadOptions(
    bool IncludeParents = true,
    bool IncludeBases = true,
    bool IncludeDynamics = true);
