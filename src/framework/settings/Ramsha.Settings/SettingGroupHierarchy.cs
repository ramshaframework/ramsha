namespace Ramsha.Settings;

/// <summary>
/// Shared graph rules for static and replacement (including future persisted) setting group catalogs.
/// </summary>
public static class SettingGroupHierarchy
{
    /// <summary>
    /// Validates uniqueness, name length, parent existence, and acyclicity of <paramref name="groups"/>.
    /// </summary>
    /// <param name="groups">The setting group definitions to validate.</param>
    public static void Validate(IReadOnlyList<SettingGroupDefinition> groups)
    {
        var map = new Dictionary<string, SettingGroupDefinition>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            if (string.IsNullOrWhiteSpace(group.Name) || group.Name.Length > 192)
            {
                throw new InvalidOperationException("Setting group names must contain 1 to 192 characters.");
            }

            if (!map.TryAdd(group.Name, group))
            {
                throw new InvalidOperationException($"Duplicate setting group '{group.Name}'.");
            }
        }

        foreach (var group in groups)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { group.Name };
            var parent = group.ParentName;
            while (parent is not null)
            {
                if (!map.TryGetValue(parent, out var ancestor))
                {
                    throw new InvalidOperationException($"Unknown parent group '{parent}'.");
                }

                if (!seen.Add(parent))
                {
                    throw new InvalidOperationException("Setting group hierarchy contains a cycle.");
                }

                parent = ancestor.ParentName;
            }
        }
    }

    /// <summary>
    /// Returns the set of group names consisting of <paramref name="name"/> and optionally all of its descendants.
    /// </summary>
    /// <param name="groups">All known setting group definitions.</param>
    /// <param name="name">The root group name to select.</param>
    /// <param name="includeChildren">Whether to include descendant group names.</param>
    public static IReadOnlySet<string> SelectNames(
        IReadOnlyList<SettingGroupDefinition> groups,
        string name,
        bool includeChildren)
    {
        Validate(groups);
        var selected = new HashSet<string>(StringComparer.Ordinal);
        if (!groups.Any(g => g.Name == name))
        {
            return selected;
        }

        selected.Add(name);
        if (!includeChildren)
        {
            return selected;
        }

        var queue = new Queue<string>();
        queue.Enqueue(name);
        var children = groups
            .Where(g => g.ParentName is not null)
            .ToLookup(g => g.ParentName!, StringComparer.Ordinal);

        while (queue.TryDequeue(out var parent))
        {
            foreach (var child in children[parent])
            {
                if (selected.Add(child.Name))
                {
                    queue.Enqueue(child.Name);
                }
            }
        }

        return selected;
    }
}
