namespace Ramsha;

/// <summary>
/// Contract for successful results carrying a payload value.
/// </summary>
public interface IRamshaValueSuccessResult : IRamshaSuccessResult
{
    /// <summary>Gets the boxed result payload.</summary>
    object Value { get; }
}

/// <summary>
/// Contract for successful paged list results carrying pagination metadata.
/// </summary>
public interface IRamshaPagedResult : IRamshaValueSuccessResult
{
    /// <summary>Gets pagination metadata describing the returned page.</summary>
    RamshaPagedInfo PagedInfo { get; }
}

/// <summary>
/// Pagination metadata returned alongside a paged result payload.
/// </summary>
public record RamshaPagedInfo(int Total, int PageSize, int PageNumber);
