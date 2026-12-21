namespace Ramsha.Common.Domain;

/// <summary>
/// Ordering operations supported by specifications.
/// </summary>
public enum OrderTypeEnum
{
    /// <summary>Primary ascending sort.</summary>
    OrderBy = 1,

    /// <summary>Primary descending sort.</summary>
    OrderByDescending = 2,

    /// <summary>Secondary ascending sort.</summary>
    ThenBy = 3,

    /// <summary>Secondary descending sort.</summary>
    ThenByDescending = 4
}
