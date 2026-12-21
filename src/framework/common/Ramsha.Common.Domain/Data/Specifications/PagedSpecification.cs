namespace Ramsha.Common.Domain;

/// <summary>
/// Pagination is over source entities, before projection. With SelectMany,
/// PageSize/Total describe parents, not the number of flattened result rows.
/// </summary>
public interface IPageSpecification<T> : ISpecification<T>
{
    /// <summary>Gets the pagination parameters applied to the query.</summary>
    PaginationParams PaginationParams { get; }
}

/// <summary>
/// Projected specification carrying pagination parameters over source entities.
/// </summary>
public interface IPageSpecification<T, TResult> : ISpecification<T, TResult>, IPageSpecification<T>
{
}

/// <summary>
/// Base specification pre-configured with <see cref="Skip"/> and <see cref="Take"/> from <see cref="PaginationParams"/>.
/// </summary>
public class PageSpecification<T> : Specification<T>, IPageSpecification<T>
{
    private PaginationParams _paginationParams = null!;

    /// <summary>Initializes a new instance of <see cref="PageSpecification{T}"/>.</summary>
    public PageSpecification(PaginationParams paginationParams) => PaginationParams = paginationParams;

    /// <inheritdoc />
    public PaginationParams PaginationParams
    {
        get => _paginationParams;
        init
        {
            var skip = SpecificationPaging.CalculateSkip(value);
            _paginationParams = value;
            Skip = skip;
            Take = value.PageSize;
        }
    }
}

/// <summary>
/// Base projected specification pre-configured with <see cref="Skip"/> and <see cref="Take"/> from <see cref="PaginationParams"/>.
/// </summary>
public class PageSpecification<T, TResult> : Specification<T, TResult>, IPageSpecification<T, TResult>
{
    private PaginationParams _paginationParams = null!;

    /// <summary>Initializes a new instance of <see cref="PageSpecification{T, TResult}"/>.</summary>
    public PageSpecification(PaginationParams paginationParams) => PaginationParams = paginationParams;

    /// <inheritdoc />
    public PaginationParams PaginationParams
    {
        get => _paginationParams;
        init
        {
            var skip = SpecificationPaging.CalculateSkip(value);
            _paginationParams = value;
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
        {
            throw new ArgumentOutOfRangeException(nameof(paginationParams), "PageSize must be greater than zero.");
        }

        if (paginationParams.PageNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(paginationParams), "PageNumber must be greater than zero.");
        }

        var offset = ((long)paginationParams.PageNumber - 1) * paginationParams.PageSize;
        if (offset > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(paginationParams), "The requested page offset exceeds Int32.MaxValue.");
        }

        return (int)offset;
    }
}
