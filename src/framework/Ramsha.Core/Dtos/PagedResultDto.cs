namespace Ramsha;

/// <summary>
/// A directory page. TotalCount is calculated after filtering, before paging.
/// </summary>
public sealed record PagedResultDto<T>(int TotalCount, int PageNumber, int PageSize, IReadOnlyList<T> Items);
