using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ramsha.Caching;

namespace Ramsha.Localization;

/// <summary>
/// Built-in localization resource store that loads embedded and physical JSON files
/// and invalidates cached resources when watched files change.
/// </summary>
public sealed class JsonLocalizationResourcesStore
    : LocalizationResourceStore, IDisposable, ILocalizationResourceChangeTracker
{
    private readonly object _watcherLock = new();
    private bool _disposed;
    private readonly Dictionary<string, FileSystemWatcher> _watchers = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _resourcePaths = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private readonly RamshaLocalizationOptions _options;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger _logger;
    private readonly IRamshaCache _cache;

    /// <summary>
    /// Initializes a new instance of <see cref="JsonLocalizationResourcesStore"/>.
    /// </summary>
    /// <param name="options">Configured localization options.</param>
    /// <param name="logger">Logger for load and watcher diagnostics.</param>
    /// <param name="ramshaCache">Cache invalidated when watched JSON files change.</param>
    public JsonLocalizationResourcesStore(
        IOptions<RamshaLocalizationOptions> options,
        ILogger<JsonLocalizationResourcesStore> logger,
        IRamshaCache ramshaCache)
        : base("J")
    {
        _cache = ramshaCache;
        _options = options.Value;
        _logger = logger;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
    }

    /// <inheritdoc />
    public override async Task FillAsync(
        Dictionary<string, string> result,
        ResourceDefinition rootResource,
        IReadOnlyList<ResourceDefinition> resourceHierarchy,
        string culture,
        CancellationToken ct = default)
    {
        Watch(resourceHierarchy);
        var files = ResolveFileNames(culture).ToList();

        foreach (var resource in resourceHierarchy)
        {
            // Embedded defaults participate in the same parent-first hierarchy
            // as physical JSON. A child's values still override its base resource.
            if (resource.EmbeddedJsonAssembly is { } assembly)
            {
                using var stream = assembly.GetManifestResourceStream($"{resource.EmbeddedJsonPrefix}.{culture}.json");
                if (stream is not null)
                {
                    var embedded = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(stream, _jsonOptions, ct);
                    if (embedded is not null)
                    {
                        foreach (var entry in embedded)
                        {
                            result[entry.Key] = entry.Value;
                        }
                    }
                }
            }

            var resourcePath = resource.GetPathOrDefault(_options.ResourcesPath);

            foreach (var file in files)
            {
                var path = Path.Combine(resourcePath, file);
                if (!File.Exists(path))
                {
                    continue;
                }

                try
                {
                    var json = await File.ReadAllTextAsync(path, ct);
                    var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json, _jsonOptions);

                    if (data != null)
                    {
                        foreach (var kv in data)
                        {
                            result[kv.Key] = kv.Value;
                        }
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to load {Path}", path);
                }
            }
        }
    }

    /// <inheritdoc />
    public void Watch(IReadOnlyList<ResourceDefinition> resources)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        lock (_watcherLock)
        {
            if (_disposed)
            {
                return;
            }

            // Register every resource before creating/enabling any watcher so a
            // synchronous FileSystemWatcher.Error notification cannot observe a
            // partially registered batch via re-entrant locking.
            var watchPaths = new HashSet<string>(comparer);
            var requestedPaths = new HashSet<string>(comparer);
            foreach (var resource in resources)
            {
                var path = GetResourcePath(resource);
                requestedPaths.Add(path);
                if (!_resourcePaths.TryGetValue(path, out var names))
                {
                    _resourcePaths[path] = names = new HashSet<string>(StringComparer.Ordinal);
                }

                names.Add(resource.Name);

                // Watch from outside the resource directory so replacement/deletion
                // of that directory does not detach its only watcher. For missing
                // parents, walk up to the nearest existing ancestor.
                var watchPath = Path.GetDirectoryName(path) ?? path;
                while (!Directory.Exists(watchPath))
                {
                    var parent = Path.GetDirectoryName(watchPath);
                    if (parent is null)
                    {
                        break;
                    }

                    watchPath = parent;
                }

                watchPaths.Add(watchPath);
            }

            // A warm cache may contain another resource that has never been read in
            // this process. It shares the same physical files and must be invalidated too.
            foreach (var resource in _options.Resources.Values)
            {
                var path = GetResourcePath(resource);
                if (requestedPaths.Contains(path))
                {
                    _resourcePaths[path].Add(resource.Name);
                }
            }

            foreach (var watchPath in watchPaths.OrderBy(p => p.Length))
            {
                if (_watchers.Keys.Any(existing =>
                        string.Equals(existing, watchPath, comparison) ||
                        watchPath.StartsWith(Path.TrimEndingDirectorySeparator(existing) + Path.DirectorySeparatorChar, comparison)))
                {
                    continue;
                }

                var watcher = new FileSystemWatcher(watchPath)
                {
                    Filter = "*",
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName |
                        NotifyFilters.DirectoryName | NotifyFilters.Size
                };
                watcher.Changed += OnFileChanged;
                watcher.Created += OnFileChanged;
                watcher.Deleted += OnFileChanged;
                watcher.Renamed += OnFileChanged;
                watcher.Error += (_, e) =>
                {
                    _logger.LogWarning(e.GetException(), "Localization file watcher lost notifications for {Path}", watchPath);
                    _ = Task.Run(() => InvalidateAsync(null));
                };
                _watchers[watchPath] = watcher;
                watcher.EnableRaisingEvents = true;
                _logger.LogInformation("Watching localization files under {Path}", watchPath);
            }
        }
    }

    private string GetResourcePath(ResourceDefinition resource)
        => Path.TrimEndingDirectorySeparator(Path.GetFullPath(resource.GetPathOrDefault(_options.ResourcesPath)));

    private static IEnumerable<string> ResolveFileNames(string culture)
    {
        // Culture fallback is owned exclusively by RamshaResourcesLoader.
        yield return $"{culture}.json";
    }

    private void OnFileChanged(object? sender, FileSystemEventArgs e)
    {
        // Renames can remove a JSON file or move a complete resource directory.
        _ = InvalidateAsync(e);
    }

    private async Task InvalidateAsync(FileSystemEventArgs? change)
    {
        try
        {
            // Invalidate every notification after the write settles. Do not drop the
            // final save in a burst (editors often replace files using rename).
            await Task.Delay(200);

            string[] tags;
            lock (_watcherLock)
            {
                if (_disposed)
                {
                    return;
                }

                var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                bool Affects(string directory, string changed)
                {
                    changed = Path.TrimEndingDirectorySeparator(Path.GetFullPath(changed));
                    return (changed.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(Path.GetDirectoryName(changed), directory, comparison)) ||
                        string.Equals(directory, changed, comparison) ||
                        directory.StartsWith(changed, comparison) &&
                            (changed.EndsWith(Path.DirectorySeparatorChar) || directory.Length > changed.Length && directory[changed.Length] == Path.DirectorySeparatorChar);
                }

                // Take the snapshot after the debounce: another resource can be
                // registered for this directory while a write is settling.
                tags = _resourcePaths
                    .Where(p => change is null || Affects(p.Key, change.FullPath) ||
                        (change is RenamedEventArgs renamed && Affects(p.Key, renamed.OldFullPath)))
                    .SelectMany(p => p.Value)
                    .Distinct(StringComparer.Ordinal)
                    .Select(name => RamshaResourcesLoader.ResourceTagPrefix + name)
                    .ToArray();
            }

            if (tags.Length != 0)
            {
                await _cache.RemoveByTagAsync(tags);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing localization cache after file change");
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_watcherLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (var watcher in _watchers.Values)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }

            _watchers.Clear();
            _resourcePaths.Clear();
        }
    }
}
