namespace Ramsha.Localization;

/// <summary>Independent controls for culture fallback, resource inheritance and runtime overrides.</summary>
public sealed record LocalizationResourceReadOptions(
    bool IncludeParents = true,
    bool IncludeBases = true,
    bool IncludeDynamics = true);
