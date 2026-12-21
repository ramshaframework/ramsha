using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

/// <summary>
/// Encapsulates a LIKE search selector, term, and logical OR-group index.
/// </summary>
public class SearchExpressionInfo<T>
{
    private Func<T, string?>? _selectorFunc;

    /// <summary>
    /// Creates an instance of <see cref="SearchExpressionInfo{T}"/>.
    /// </summary>
    /// <param name="selector">The property to apply the SQL LIKE against.</param>
    /// <param name="searchTerm">The value to use for the SQL LIKE.</param>
    /// <param name="searchGroup">The index used to group sets of selectors and search terms together.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="selector"/> is null.</exception>
    /// <exception cref="ArgumentException">If <paramref name="searchTerm"/> is null or empty.</exception>
    public SearchExpressionInfo(Expression<Func<T, string?>> selector, string searchTerm, int searchGroup = 1)
    {
        _ = selector ?? throw new ArgumentNullException(nameof(selector));
        if (string.IsNullOrEmpty(searchTerm))
        {
            throw new ArgumentException("The search term can not be null or empty.");
        }

        Selector = selector;
        SearchTerm = searchTerm;
        SearchGroup = searchGroup;
    }

    /// <summary>
    /// The property to apply the SQL LIKE against.
    /// </summary>
    public Expression<Func<T, string?>> Selector { get; }

    /// <summary>
    /// The value to use for the SQL LIKE.
    /// </summary>
    public string SearchTerm { get; }

    /// <summary>
    /// The index used to group sets of selectors and search terms together.
    /// </summary>
    public int SearchGroup { get; }

    /// <summary>
    /// Compiled <see cref="Selector"/>.
    /// </summary>
    public Func<T, string?> SelectorFunc => _selectorFunc ??= Selector.Compile();
}
