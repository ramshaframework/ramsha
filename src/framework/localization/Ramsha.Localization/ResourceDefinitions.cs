using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// Dictionary of registered <see cref="ResourceDefinition"/> instances with hierarchy resolution helpers.
/// </summary>
public class ResourceDefinitions : Dictionary<string, ResourceDefinition>
{
    /// <summary>
    /// Retrieves a registered resource definition by logical name.
    /// </summary>
    /// <param name="resourceName">The logical resource name.</param>
    /// <returns>The matching <see cref="ResourceDefinition"/>.</returns>
    public ResourceDefinition Get(string resourceName)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
        {
            throw new ArgumentException("Resource name cannot be null or empty", nameof(resourceName));
        }

        if (!TryGetValue(resourceName, out var resource))
        {
            throw new KeyNotFoundException($"Resource '{resourceName}' not found ");
        }

        return resource;
    }

    /// <summary>
    /// Retrieves a registered resource definition by marker type.
    /// </summary>
    /// <typeparam name="ResourceType">The localization resource marker type.</typeparam>
    /// <returns>The matching <see cref="ResourceDefinition"/>.</returns>
    public ResourceDefinition Get<ResourceType>()
    {
        var resourceName = ResourceNameAttribute.GetName(typeof(ResourceType));
        return Get(resourceName);
    }

    /// <summary>
    /// Registers a new localization resource definition under <paramref name="resourceName"/>.
    /// </summary>
    /// <param name="resourceName">The unique logical resource name.</param>
    /// <returns>The newly created <see cref="ResourceDefinition"/> for fluent configuration.</returns>
    public ResourceDefinition Add(string resourceName)
    {
        if (string.IsNullOrWhiteSpace(resourceName))
        {
            throw new ArgumentException("Resource name cannot be null or empty", nameof(resourceName));
        }

        if (ContainsKey(resourceName))
        {
            throw new InvalidOperationException($"Resource '{resourceName}' already exists");
        }

        var resource = new ResourceDefinition(resourceName);
        this[resourceName] = resource;
        return resource;
    }

    /// <summary>
    /// Registers a new localization resource definition using <typeparamref name="ResourceType"/>'s logical name.
    /// </summary>
    /// <typeparam name="ResourceType">The localization resource marker type.</typeparam>
    /// <returns>The newly created <see cref="ResourceDefinition"/> for fluent configuration.</returns>
    public ResourceDefinition Add<ResourceType>()
    {
        var resourceName = ResourceNameAttribute.GetName(typeof(ResourceType));
        return Add(resourceName);
    }

    /// <summary>
    /// Returns the topologically ordered inheritance hierarchy (base resources first, <paramref name="root"/> last).
    /// Throws if an unknown base resource or circular dependency is encountered.
    /// </summary>
    /// <param name="root">The root resource definition.</param>
    /// <returns>The ordered hierarchy list.</returns>
    public IReadOnlyList<ResourceDefinition> GetHierarchy(ResourceDefinition root)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<ResourceDefinition>();

        void Visit(ResourceDefinition current)
        {
            if (visiting.Contains(current.Name))
            {
                throw new InvalidOperationException($"Circular localization resource dependency: {current.Name}");
            }

            if (visited.Contains(current.Name))
            {
                return;
            }

            visiting.Add(current.Name);
            foreach (var name in current.Extends)
            {
                if (!TryGetValue(name, out var parent))
                {
                    throw new InvalidOperationException($"Resource '{current.Name}' extends unknown resource '{name}'.");
                }

                Visit(parent);
            }

            visiting.Remove(current.Name);
            visited.Add(current.Name);
            ordered.Add(current);
        }

        Visit(root);
        return ordered;
    }
}
