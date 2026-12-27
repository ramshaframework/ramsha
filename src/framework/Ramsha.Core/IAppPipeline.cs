namespace Ramsha;

/// <summary>
/// Ordered, mutable middleware/configuration pipeline executed against <typeparamref name="TApp"/>.
/// </summary>
public interface IRamshaAppPipeline<TApp>
{
    /// <summary>Replaces the action of an existing replaceable entry keeping its name.</summary>
    IRamshaAppPipeline<TApp> Replace(string targetName, Action<TApp> newConfigure, RamshaPipelineEntryOptions? options = null);

    /// <summary>Replaces an existing replaceable entry with a new name and action, preserving its condition and omitted options.</summary>
    IRamshaAppPipeline<TApp> Replace(string targetName, string newName, Action<TApp> newConfigure, RamshaPipelineEntryOptions? options = null);

    /// <summary>Appends a named pipeline entry.</summary>
    IRamshaAppPipeline<TApp> Use(string name, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null);

    /// <summary>Inserts a named pipeline entry immediately before <paramref name="targetName"/>.</summary>
    IRamshaAppPipeline<TApp> UseBefore(string targetName, string name, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null);

    /// <summary>Inserts a named pipeline entry immediately after <paramref name="targetName"/>.</summary>
    IRamshaAppPipeline<TApp> UseAfter(string targetName, string name, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null);

    /// <summary>Appends an anonymous pipeline entry.</summary>
    IRamshaAppPipeline<TApp> Use(Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null);

    /// <summary>Inserts an anonymous pipeline entry immediately before <paramref name="targetName"/>.</summary>
    IRamshaAppPipeline<TApp> UseBefore(string targetName, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null);

    /// <summary>Inserts an anonymous pipeline entry immediately after <paramref name="targetName"/>.</summary>
    IRamshaAppPipeline<TApp> UseAfter(string targetName, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null);

    /// <summary>Moves an existing movable entry immediately before <paramref name="targetName"/>.</summary>
    IRamshaAppPipeline<TApp> MoveBefore(string entryName, string targetName);

    /// <summary>Moves an existing movable entry immediately after <paramref name="targetName"/>.</summary>
    IRamshaAppPipeline<TApp> MoveAfter(string entryName, string targetName);

    /// <summary>Removes a removable entry by name, returning <see langword="true"/> if removed.</summary>
    bool Remove(string name);

    /// <summary>Executes entries whose conditions evaluate to <see langword="true"/> once; aborts at the first failure.</summary>
    void Apply(TApp app);

    /// <summary>Returns a read-only snapshot of configured pipeline entries.</summary>
    IReadOnlyList<PipelineEntry<TApp>> GetEntries();
}

/// <summary>
/// Default implementation of <see cref="IRamshaAppPipeline{TApp}"/>.
/// </summary>
public class RamshaAppPipeline<TApp> : IRamshaAppPipeline<TApp>
{
    private bool _applied;
    private readonly List<PipelineEntry<TApp>> _entries = new();
    private static int _anonymousIndex;

    /// <inheritdoc />
    public IReadOnlyList<PipelineEntry<TApp>> GetEntries() => _entries.AsReadOnly();

    private static string GetAnonymousName() => $"__anonymous_{Interlocked.Increment(ref _anonymousIndex)}";

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> Replace(string targetName, Action<TApp> newConfigure, RamshaPipelineEntryOptions? options = null)
    {
        return Replace(targetName, targetName, newConfigure, options);
    }

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> Replace(string targetName, string newName, Action<TApp> newConfigure, RamshaPipelineEntryOptions? options = null)
    {
        if (string.IsNullOrEmpty(targetName))
        {
            throw new ArgumentNullException(nameof(targetName));
        }

        var index = _entries.FindIndex(e => e.Name == targetName);
        if (index < 0)
        {
            throw new InvalidOperationException($"No pipeline entry found with name '{targetName}'.");
        }

        var entry = _entries[index];
        if (!entry.Options.CanReplace)
        {
            throw new InvalidOperationException($"The pipeline entry '{targetName}' cannot be replaced");
        }

        _entries[index] = new PipelineEntry<TApp>(newConfigure, newName, options ?? entry.Options, entry.Condition);
        return this;
    }

    #region Use Overloads

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> Use(string name, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentNullException(nameof(name));
        }

        return AddEntry(configure, name, options, condition);
    }

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> Use(Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        return AddEntry(configure, GetAnonymousName(), options, condition);
    }

    #endregion

    #region UseBefore Overloads

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> UseBefore(string targetName, string name, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        if (string.IsNullOrEmpty(targetName))
        {
            throw new ArgumentNullException(nameof(targetName));
        }

        return InsertBefore(targetName, configure, name, options, condition);
    }

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> UseBefore(string targetName, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        return InsertBefore(targetName, configure, GetAnonymousName(), options, condition);
    }

    #endregion

    #region UseAfter Overloads

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> UseAfter(string targetName, string name, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        if (string.IsNullOrEmpty(targetName))
        {
            throw new ArgumentNullException(nameof(targetName));
        }

        return InsertAfter(targetName, configure, name, options, condition);
    }

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> UseAfter(string targetName, Action<TApp> configure, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        return InsertAfter(targetName, configure, GetAnonymousName(), options, condition);
    }

    #endregion

    #region Move & Remove

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> MoveBefore(string entryName, string targetName)
    {
        var index = _entries.FindIndex(e => e.Name == entryName);
        var targetIndex = _entries.FindIndex(e => e.Name == targetName);
        if (index < 0 || targetIndex < 0 || index == targetIndex)
        {
            return this;
        }

        var entry = _entries[index];
        if (!entry.Options.CanMove)
        {
            throw new InvalidOperationException($"The pipeline entry '{entryName}' cannot be moved");
        }

        _entries.RemoveAt(index);
        targetIndex = _entries.FindIndex(e => e.Name == targetName);
        _entries.Insert(targetIndex, entry);
        return this;
    }

    /// <inheritdoc />
    public IRamshaAppPipeline<TApp> MoveAfter(string entryName, string targetName)
    {
        var index = _entries.FindIndex(e => e.Name == entryName);
        var targetIndex = _entries.FindIndex(e => e.Name == targetName);
        if (index < 0 || targetIndex < 0 || index == targetIndex)
        {
            return this;
        }

        var entry = _entries[index];
        if (!entry.Options.CanMove)
        {
            throw new InvalidOperationException($"The pipeline entry '{entryName}' cannot be moved");
        }

        _entries.RemoveAt(index);
        targetIndex = _entries.FindIndex(e => e.Name == targetName);
        _entries.Insert(targetIndex + 1, entry);
        return this;
    }

    /// <inheritdoc />
    public bool Remove(string name)
    {
        var index = _entries.FindIndex(e => e.Name == name);
        if (index >= 0)
        {
            var entry = _entries[index];
            if (!entry.Options.CanRemove)
            {
                throw new InvalidOperationException($"The pipeline entry '{name}' cannot be removed");
            }

            _entries.RemoveAt(index);
            return true;
        }

        return false;
    }

    #endregion

    #region Apply

    /// <inheritdoc />
    public void Apply(TApp app)
    {
        if (_applied)
        {
            return;
        }

        foreach (var entry in _entries)
        {
            try
            {
                if (entry.Condition())
                {
                    entry.Action(app);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Error executing pipeline entry '{entry.Name}': {ex.Message}", ex);
            }
        }

        _applied = true;
    }

    #endregion

    #region Internal Helpers

    private IRamshaAppPipeline<TApp> AddEntry(Action<TApp> configure, string name, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        var entry = new PipelineEntry<TApp>(configure, name, options, condition);
        _entries.Add(entry);
        return this;
    }

    private IRamshaAppPipeline<TApp> InsertBefore(string targetName, Action<TApp> configure, string name, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        var index = _entries.FindIndex(e => e.Name == targetName);
        var entry = new PipelineEntry<TApp>(configure, name, options, condition);
        if (index >= 0)
        {
            _entries.Insert(index, entry);
        }
        else
        {
            _entries.Insert(0, entry);
        }

        return this;
    }

    private IRamshaAppPipeline<TApp> InsertAfter(string targetName, Action<TApp> configure, string name, RamshaPipelineEntryOptions? options = null, Func<bool>? condition = null)
    {
        var index = _entries.FindIndex(e => e.Name == targetName);
        var entry = new PipelineEntry<TApp>(configure, name, options, condition);
        if (index >= 0)
        {
            _entries.Insert(index + 1, entry);
        }
        else
        {
            _entries.Add(entry);
        }

        return this;
    }

    #endregion
}

/// <summary>
/// Represents a single registered step inside a <see cref="RamshaAppPipeline{TApp}"/>.
/// </summary>
public class PipelineEntry<TApp>
{
    private static int _globalIndex;

    /// <summary>Gets the guard predicate evaluated before executing <see cref="Action"/>.</summary>
    public Func<bool> Condition { get; }

    /// <summary>Gets the monotonic index assigned when this entry was created.</summary>
    public int InsertionIndex { get; }

    /// <summary>Gets the configuration callback executed against the app instance.</summary>
    public Action<TApp> Action { get; }

    /// <summary>Gets the entry name.</summary>
    public string Name { get; }

    /// <summary>Gets mutability constraints controlling move, replace, and remove operations.</summary>
    public RamshaPipelineEntryOptions Options { get; }

    /// <summary>Initializes a new instance of <see cref="PipelineEntry{TApp}"/>.</summary>
    public PipelineEntry(
        Action<TApp> action,
        string name,
        RamshaPipelineEntryOptions? options = null,
        Func<bool>? condition = null)
    {
        Action = action ?? throw new ArgumentNullException(nameof(action));
        Name = string.IsNullOrEmpty(name) ? $"__unnamed_{Interlocked.Increment(ref _globalIndex)}" : name;
        InsertionIndex = Interlocked.Increment(ref _globalIndex);
        Options = options ??= new RamshaPipelineEntryOptions();
        Condition = condition ?? (() => true);
    }

    /// <inheritdoc />
    public override string ToString() => $"PipelineEntry(Name={Name}, Index={InsertionIndex})";
}

/// <summary>
/// Controls whether a pipeline entry may be moved, replaced, or removed.
/// </summary>
public class RamshaPipelineEntryOptions
{
    /// <summary>Gets or sets whether the entry can be moved within the pipeline.</summary>
    public bool CanMove { get; set; } = true;

    /// <summary>Gets or sets whether the entry can be replaced.</summary>
    public bool CanReplace { get; set; } = true;

    /// <summary>Gets or sets whether the entry can be removed.</summary>
    public bool CanRemove { get; set; } = true;
}
