using System.Reflection;

namespace Ramsha;

/// <summary>
/// Discovers loaded assemblies that directly or transitively reference Ramsha marker types.
/// </summary>
public class RamshaAssemblyHelpers
{
    private static bool _loaded;
    private static int _assemblyCount;
    private static string[] _exclude = ["Microsoft.", "System.", "AspNetCore"];
    private static List<Assembly> _cachedAssemblies = [];
    private static readonly object _lock = new();

    /// <summary>Caches non-dynamic loaded assemblies excluding framework prefixes.</summary>
    public static void LoadSolutionDlls(string[]? exclude = null)
    {
        lock (_lock)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            if (_loaded && (exclude is null || exclude.SequenceEqual(_exclude)) && assemblies.Length == _assemblyCount)
            {
                return;
            }

            if (exclude is not null)
            {
                _exclude = exclude;
            }

            _cachedAssemblies = assemblies
                .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.FullName) && !_exclude.Any(a.FullName.StartsWith))
                .ToList();
            _assemblyCount = assemblies.Length;
            _loaded = true;
        }
    }

    /// <summary>Returns assemblies that directly or transitively reference the assembly declaring <paramref name="type"/>.</summary>
    public static IEnumerable<Assembly> GetAssembliesWithAccessTo(Type type)
    {
        LoadSolutionDlls();
        var target = type.Assembly.GetName().Name!;
        var result = new HashSet<Assembly>();

        foreach (var asm in _cachedAssemblies)
        {
            if (HasReferenceRecursive(asm, target, new HashSet<string>()))
            {
                result.Add(asm);
            }
        }

        result.Add(type.Assembly);
        return result;
    }

    private static bool HasReferenceRecursive(Assembly asm, string target, HashSet<string> visited)
    {
        if (!visited.Add(asm.GetName().Name!))
        {
            return false;
        }

        try
        {
            foreach (var r in asm.GetReferencedAssemblies())
            {
                if (string.Equals(r.Name, target, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                var loaded = _cachedAssemblies
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, r.Name, StringComparison.OrdinalIgnoreCase));

                if (loaded != null && HasReferenceRecursive(loaded, target, visited))
                {
                    return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    /// <summary>Returns assemblies with transitive access to <see cref="IRamshaModule"/>.</summary>
    public static IEnumerable<Assembly> GetAssembliesWithAccessToRamsha()
    {
        return GetAssembliesWithAccessTo(typeof(IRamshaModule));
    }

    /// <summary>Returns assemblies that directly reference the assembly declaring <paramref name="referenceMarker"/>.</summary>
    public static IEnumerable<Assembly> GetAssembliesWithDirectReferenceTo(Type referenceMarker)
    {
        LoadSolutionDlls();
        var ramshaAssembly = referenceMarker.Assembly;
        var ramshaName = ramshaAssembly.GetName().Name!;

        var referencing = _cachedAssemblies
            .Where(a =>
            {
                try
                {
                    return a.GetReferencedAssemblies()
                        .Any(r => string.Equals(r.Name, ramshaName, StringComparison.OrdinalIgnoreCase));
                }
                catch
                {
                    return false;
                }
            })
            .ToList();

        referencing.Add(ramshaAssembly);

        return referencing.Distinct().ToList();
    }
}
