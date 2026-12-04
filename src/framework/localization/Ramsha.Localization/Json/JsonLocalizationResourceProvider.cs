using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ramsha.Caching;

namespace Ramsha.Localization;

public sealed class JsonLocalizationResourcesStore
    : LocalizationResourceStore, IDisposable
{
    private readonly object _watcherLock = new();
    private bool _disposed;
    private readonly Dictionary<string, FileSystemWatcher> _watchers = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private readonly RamshaLocalizationOptions _options;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger _logger;
    private readonly IRamshaCache _cache;
    public JsonLocalizationResourcesStore(
        IOptions<RamshaLocalizationOptions> options,
        ILogger<JsonLocalizationResourcesStore> logger,
        IRamshaCache ramshaCache) : base("J")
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

    public override async Task FillAsync(
        Dictionary<string, string> result,
        ResourceDefinition rootResource,
        IReadOnlyList<ResourceDefinition> resourceHierarchy,
        string culture,
        CancellationToken ct = default)
    {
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
                        foreach (var entry in embedded) result[entry.Key] = entry.Value;
                }
            }

            var resourcePath = resource.GetPathOrDefault(_options.ResourcesPath);

            foreach (var file in files)
            {
                var path = Path.Combine(resourcePath, file);
                if (!File.Exists(path))
                    continue;

                try
                {
                    var json = await File.ReadAllTextAsync(path, ct);
                    var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json, _jsonOptions);

                    if (data != null)
                    {
                        foreach (var kv in data)
                            result[kv.Key] = kv.Value;
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to load {Path}", path);
                }
            }
        }

        SetupFileWatchers(resourceHierarchy, culture);

    }

    private void SetupFileWatchers(
        IReadOnlyList<ResourceDefinition> resourceHierarchy,
         string culture
    )
    {
        lock (_watcherLock)
        {
            if (_disposed)
                return;

            SetupFileWatchersCore(resourceHierarchy, culture);
        }
    }

    private void SetupFileWatchersCore(IReadOnlyList<ResourceDefinition> resourceHierarchy, string culture)
    {
        foreach (var resource in resourceHierarchy)
        {
            var path = Path.GetFullPath(resource.GetPathOrDefault(_options.ResourcesPath));


            // Database-only resources need not have a JSON directory.
            if (!Directory.Exists(path)) continue;
            if (!_watchers.ContainsKey(path))
            {
                var watcher = new FileSystemWatcher(path)
                {
                    Filter = "*.json",
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
                    EnableRaisingEvents = true
                };

                watcher.Changed += (sender, e) => OnFileChanged(sender, e, resource);
                watcher.Created += (sender, e) => OnFileChanged(sender, e, resource);
                watcher.Deleted += (sender, e) => OnFileChanged(sender, e, resource);
                watcher.Renamed += (sender, e) => OnFileChanged(sender, e, resource);

                _watchers[path] = watcher;
                _logger.LogInformation("Watching: {Path} for resource {Resource}", path, resource.Name);
            }
        }
    }


    private static IEnumerable<string> ResolveFileNames(string culture)
    {
        // Culture fallback is owned exclusively by RamshaResourcesLoader.
        yield return $"{culture}.json";
    }



    private void OnFileChanged(
     object? _,
     FileSystemEventArgs e,
     ResourceDefinition changedResource)
    {
        if (e.Name is null || !e.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return;

        // Invalidate for every notification. Leading-edge debounce can miss the
        // final write when a file is saved repeatedly during cache repopulation.
        _ = HandleFileChangeAsync(e, changedResource);
    }

    private async Task HandleFileChangeAsync(
    FileSystemEventArgs e,
    ResourceDefinition changedResource)
    {
        try
        {
            await Task.Delay(200);

            _logger.LogInformation(
                "File changed: {File} , clearing cache , changed resource {ChangedResource}",
                e.Name,
                changedResource.Name);

            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var directory = Path.GetDirectoryName(e.FullPath);
            var tags = _options.Resources.Values
                .Where(resource => string.Equals(Path.GetFullPath(resource.GetPathOrDefault(_options.ResourcesPath)), directory, comparison))
                .Select(resource => RamshaResourcesLoader.ResourceTagPrefix + resource.Name)
                .Append(RamshaResourcesLoader.ResourceTagPrefix + changedResource.Name)
                .Distinct().ToArray();
            await _cache.RemoveByTagAsync(tags);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error clearing cache after file change for resource {Resource}",
                changedResource.Name);
        }
    }




    public void Dispose()
    {
        lock (_watcherLock)
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var watcher in _watchers.Values)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }
            _watchers.Clear();
        }
    }
}

