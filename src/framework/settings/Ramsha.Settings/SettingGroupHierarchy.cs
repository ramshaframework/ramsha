namespace Ramsha.Settings;

/// <summary>Shared graph rules for static and replacement (including future persisted) catalogs.</summary>
public static class SettingGroupHierarchy
{
    public static void Validate(IReadOnlyList<SettingGroupDefinition> groups)
    {
        var map = new Dictionary<string, SettingGroupDefinition>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            if (string.IsNullOrWhiteSpace(group.Name) || group.Name.Length > 192)
                throw new InvalidOperationException("Setting group names must contain 1 to 192 characters.");
            if (!map.TryAdd(group.Name, group))
                throw new InvalidOperationException($"Duplicate setting group '{group.Name}'.");
        }
        foreach (var group in groups)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { group.Name };
            var parent = group.ParentName;
            while (parent is not null)
            {
                if (!map.TryGetValue(parent, out var ancestor))
                    throw new InvalidOperationException($"Unknown parent group '{parent}'.");
                if (!seen.Add(parent)) throw new InvalidOperationException("Setting group hierarchy contains a cycle.");
                parent = ancestor.ParentName;
            }
        }
    }

    public static IReadOnlySet<string> SelectNames(IReadOnlyList<SettingGroupDefinition> groups, string name, bool includeChildren)
    {
        Validate(groups);
        var selected = new HashSet<string>(StringComparer.Ordinal);
        if (!groups.Any(g => g.Name == name)) return selected;
        selected.Add(name);
        if (!includeChildren) return selected;
        var queue = new Queue<string>(); queue.Enqueue(name);
        var children = groups.Where(g => g.ParentName is not null).ToLookup(g => g.ParentName!, StringComparer.Ordinal);
        while (queue.TryDequeue(out var parent))
            foreach (var child in children[parent])
                if (selected.Add(child.Name)) queue.Enqueue(child.Name);
        return selected;
    }
}
