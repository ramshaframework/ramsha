namespace Ramsha.Common.Domain;

/// <summary>
/// Distinguishes top-level includes from chained navigation includes.
/// </summary>
public enum IncludeTypeEnum
{
    /// <summary>A top-level <c>Include</c> expression.</summary>
    Include = 1,

    /// <summary>A chained <c>ThenInclude</c> expression.</summary>
    ThenInclude = 2
}
