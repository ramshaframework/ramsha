using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ramsha.Common.Domain;

/// <summary>
/// Default <see cref="IGlobalQueryFilterManager"/> delegating per-filter toggles to
/// typed <see cref="IGlobalQueryFilterManager{TFilter}"/> instances.
/// </summary>
public class GlobalQueryFilterManager : IGlobalQueryFilterManager
{
    private readonly ConcurrentDictionary<Type, object> _filters;
    private readonly IServiceProvider _serviceProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="GlobalQueryFilterManager"/>.
    /// </summary>
    public GlobalQueryFilterManager(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _filters = new ConcurrentDictionary<Type, object>();
    }

    /// <inheritdoc />
    public IDisposable Enable<TFilter>()
        where TFilter : class
    {
        return GetFilter<TFilter>().Enable();
    }

    /// <inheritdoc />
    public IDisposable Disable<TFilter>()
        where TFilter : class
    {
        return GetFilter<TFilter>().Disable();
    }

    /// <inheritdoc />
    public bool IsEnabled<TFilter>()
        where TFilter : class
    {
        return GetFilter<TFilter>().IsEnabled;
    }

    private IGlobalQueryFilterManager<TFilter> GetFilter<TFilter>()
        where TFilter : class
    {
        return (_filters.GetOrAdd(
            typeof(TFilter),
            _ => _serviceProvider.GetRequiredService<IGlobalQueryFilterManager<TFilter>>()) as IGlobalQueryFilterManager<TFilter>)!;
    }
}

/// <summary>
/// Async-local manager tracking whether global query filter <typeparamref name="TFilter"/>
/// is currently enabled for the executing logical call context.
/// </summary>
/// <typeparam name="TFilter">The filter marker interface or entity base type.</typeparam>
public class GlobalQueryFilterManager<TFilter> : IGlobalQueryFilterManager<TFilter>
    where TFilter : class
{
    /// <inheritdoc />
    public bool IsEnabled
    {
        get
        {
            EnsureInitialized();
            return _filter.Value!.IsEnabled;
        }
    }

    private readonly AsyncLocal<GlobalQueryFilterState> _filter;
    private readonly GlobalQueryFilterOptions _options;

    /// <summary>
    /// Initializes a new instance of <see cref="GlobalQueryFilterManager{TFilter}"/>.
    /// </summary>
    public GlobalQueryFilterManager(IOptions<GlobalQueryFilterOptions> options)
    {
        _filter = new AsyncLocal<GlobalQueryFilterState>();
        _options = options.Value;
    }

    /// <inheritdoc />
    public IDisposable Enable()
    {
        if (IsEnabled)
        {
            return NullDisposable.Instance;
        }

        var previous = _filter.Value;
        _filter.Value = new GlobalQueryFilterState(true);

        return new OnDispose(() => _filter.Value = previous!);
    }

    /// <inheritdoc />
    public IDisposable Disable()
    {
        if (!IsEnabled)
        {
            return NullDisposable.Instance;
        }

        var previous = _filter.Value;
        _filter.Value = new GlobalQueryFilterState(false);

        return new OnDispose(() => _filter.Value = previous!);
    }

    private void EnsureInitialized()
    {
        if (_filter.Value != null)
        {
            return;
        }

        if (_options.DefaultStates != null && _options.DefaultStates.TryGetValue(typeof(TFilter), out var state))
        {
            _filter.Value = state.Clone();
        }
        else
        {
            _filter.Value = new GlobalQueryFilterState(true);
        }
    }
}
