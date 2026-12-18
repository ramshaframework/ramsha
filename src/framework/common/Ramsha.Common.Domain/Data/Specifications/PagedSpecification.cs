namespace Ramsha.Common.Domain;

/// <summary>Pagination is over source entities, before projection. With SelectMany,
/// PageSize/Total describe parents, not the number of flattened result rows.</summary>
public interface IPageSpecification<T> : ISpecification<T>
{
    PaginationParams PaginationParams { get; }
}

public interface IPageSpecification<T, TResult> : ISpecification<T, TResult>, IPageSpecification<T> { }

public class PageSpecification<T> : Specification<T>, IPageSpecification<T>
{
    private PaginationParams paginationParams = null!;
    public PageSpecification(PaginationParams paginationParams) => PaginationParams = paginationParams;

    public PaginationParams PaginationParams
    {
        get => paginationParams;
        init
        {
            var skip = SpecificationPaging.CalculateSkip(value);
            paginationParams = value;
            Skip = skip;
            Take = value.PageSize;
        }
    }
}

public class PageSpecification<T, TResult> : Specification<T, TResult>, IPageSpecification<T, TResult>
{
    private PaginationParams paginationParams = null!;
    public PageSpecification(PaginationParams paginationParams) => PaginationParams = paginationParams;

    public PaginationParams PaginationParams
    {
        get => paginationParams;
        init
        {
            var skip = SpecificationPaging.CalculateSkip(value);
            paginationParams = value;
            Skip = skip;
            Take = value.PageSize;
        }
    }
}

internal static class SpecificationPaging
{
    internal static int CalculateSkip(PaginationParams paginationParams)
    {
        ArgumentNullException.ThrowIfNull(paginationParams);
        if (paginationParams.PageSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(paginationParams), "PageSize must be greater than zero.");
        if (paginationParams.PageNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(paginationParams), "PageNumber must be greater than zero.");
        var offset = ((long)paginationParams.PageNumber - 1) * paginationParams.PageSize;
        if (offset > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(paginationParams), "The requested page offset exceeds Int32.MaxValue.");
        return (int)offset;
    }
}
